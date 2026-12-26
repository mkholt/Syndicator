using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Syndicator.Backend;
using Syndicator.Backend.Controllers;
using Syndicator.Data;
using Syndicator.Data.Auth;
using Syndicator.Data.Models;
using Microsoft.AspNetCore.Mvc;

namespace Syndicator.Tests;

public class DatabaseTests
{
    [Fact]
    public async Task WorkerSyncsSanitizedArticlesAndIsolatesOwners()
    {
        await using var connection = new SqliteConnection("Data Source=owners;Mode=Memory;Cache=Shared;Pooling=false");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SyndicatorContext>().UseSqlite(connection.ConnectionString).Options;
        await using var alice = new SyndicatorContext(options, new Owner("alice"));
        await using var bob = new SyndicatorContext(options, new Owner("bob"));
        Assert.False(alice.Database.HasPendingModelChanges());
        await alice.Database.MigrateAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(options);
        services.AddScoped<SyndicatorContext>();
        services.AddSyndicatorServices();
        services.AddHttpClient("feeds").ConfigurePrimaryHttpMessageHandler(() => new FixtureHandler());
        services.AddSingleton<FeedSyncWorker>();
        await using var provider = services.BuildServiceProvider(validateScopes: true);
        await using var scope = provider.CreateAsyncScope();
        foreach (var db in new[] { alice, bob })
        {
            var feeds = new FeedsController(db, new Services.TagService(db),
                scope.ServiceProvider.GetRequiredService<Services.ImageService>());
            var response = await feeds.CreateFeed(new Models.DTO.FeedCreate
            {
                Name = db.UserId, Url = "https://example.org/feed", Tags = ["news"]
            });
            var created = Assert.IsType<CreatedAtActionResult>(response.Result);
            Assert.Equal(Assert.Single(await feeds.GetFeeds()).Id, created.RouteValues!["id"]);
            db.ChangeTracker.Clear();
        }

        var worker = provider.GetRequiredService<FeedSyncWorker>();
        await worker.RunOnce(default);
        await worker.RunOnce(default);

        var item = await alice.Items.SingleAsync();
        Assert.Contains("<strong>formatted</strong>", item.Content);
        Assert.Contains("https://example.org/", item.Content);
        Assert.DoesNotContain("<script", item.Content);
        Assert.DoesNotContain("onerror", item.Content);
        var unread = await new ItemsController(alice, new ReaderEvents()).GetItems(Models.DTO.ItemFilter.Unread);
        Assert.Equal(item.Content, Assert.Single(unread.Value!.Items).Content);
        var tags = new TagsController(alice, new Services.TagService(alice));
        var tag = Assert.Single((await tags.GetTags()).Value!);
        var tagged = (await tags.GetItems(tag.Id, null)).Value!;
        Assert.Equal(item.ItemId, Assert.Single(tagged.Items).ItemId);
        Assert.Null(await bob.Items.SingleOrDefaultAsync(i => i.ItemId == item.ItemId));
        var otherReader = new ItemsController(bob, new ReaderEvents());
        Assert.IsType<NotFoundResult>(await otherReader.GetNotice(item.ItemId, default));
        Assert.IsType<NotFoundResult>(await otherReader.DeleteItem(item.ItemId));
        // Attaching a forged row by ID must not bypass the query filter.
        var forged = new Item { ItemId = item.ItemId };
        forged.SetOwnedBy("bob");
        bob.Remove(forged);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => bob.SaveChangesAsync());
        bob.ChangeTracker.Clear();
        var other = await bob.Items.SingleAsync();
        other.Starred = true;
        other.Unread = false;
        await bob.SaveChangesAsync();
        alice.ChangeTracker.Clear();
        Assert.False((await alice.Items.SingleAsync()).Starred);
        var status = await alice.FeedStatuses.SingleAsync();
        Assert.Equal("alice", status.Name);
        Assert.Equal("news", status.Tags);
        Assert.Equal(1, status.ItemCount);
        Assert.Equal(1, status.Unread);
        Assert.Equal(0, status.Starred);
        Assert.True(status.SyncStatus);
        Assert.Equal(1, status.SyncItemCount);
        Assert.Equal(1, (await bob.FeedStatuses.SingleAsync()).Starred);
    }

    [Fact]
    public async Task ImportMergesTagsAndPagesAreStableWithinOwner()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SyndicatorContext>().UseSqlite(connection).Options;
        await using var db = new SyndicatorContext(options, new Owner("alice"));
        await using var other = new SyndicatorContext(options, new Owner("bob"));
        await db.Database.MigrateAsync();
        var feeds = new FeedsController(db, new Services.TagService(db), null!);
        var entry = new Models.DTO.FeedCreate { Name = "Custom", Url = "https://example.org/?a=1&b=2", Tags = ["A, B"] };
        await feeds.Import(entry);
        entry.Name = "Imported";
        entry.Tags = ["News"];
        await feeds.Import(entry);
        await feeds.Import(entry);
        await new FeedsController(other, new Services.TagService(other), null!).Import(entry);
        var feed = Assert.Single(await feeds.GetFeeds());
        Assert.Equal("Custom", feed.Name);
        Assert.Equal(["A, B", "News"], feed.Tags.Order());
        var tag = (await db.Tags.SingleAsync(t => t.Name == "News")).Id;
        var date = new DateTime(2026, 1, 1).AddTicks(42);
        db.Items.AddRange(Enumerable.Range(1, 240).Select(i => new Item {
            FeedId = feed.Id, UniqueId = i.ToString(), Datetime = date.AddDays(i % 2),
            Unread = i % 4 != 0, Title = i % 3 == 0 ? "Test%" : "Other", Author = i % 3 == 1 ? "TEST%" : null
        }));
        await db.SaveChangesAsync();
        var controller = new ItemsController(db, new ReaderEvents());
        Assert.Equal(50, (await controller.GetItems()).Value!.Items.Count);
        var ordered = db.Items.Local.OrderBy(i => i.Datetime).ThenBy(i => i.ItemId).Select(i => i.ItemId).ToArray();
        var anchor = ordered[150];
        var focused = (await controller.GetItems(limit: 1, startAt: anchor)).Value!;
        Assert.Equal(anchor, Assert.Single(focused.Items).ItemId);
        var next = (await controller.GetItems(limit: 1, cursor: focused.NextCursor, startAt: anchor)).Value!;
        Assert.Equal(ordered[151], Assert.Single(next.Items).ItemId);
        Assert.Empty((await new ItemsController(other, new ReaderEvents()).GetItems(startAt: anchor)).Value!.Items);
        Assert.Equal(100, (await feeds.GetItems(feed.Id, limit: 200)).Value!.Items.Count);
        Assert.IsType<BadRequestObjectResult>((await controller.GetItems(cursor: "bad")).Result);
        Assert.Empty((await new ItemsController(other, new ReaderEvents()).GetItems()).Value!.Items);
        Assert.Empty((await controller.GetItems(search: "absent")).Value!.Items);
        var ids = new List<int>();
        string? cursor = null;
        do
        {
            var page = (await controller.GetItems(Models.DTO.ItemFilter.Unread, 13, cursor, "test%", feed.Id, tag)).Value!;
            ids.AddRange(page.Items.Select(i => i.ItemId));
            cursor = page.NextCursor;
            Assert.True(ids.Count <= 240);
        } while (cursor != null);
        Assert.Equal(db.Items.Local.Where(i => i.Unread && (i.Title == "Test%" || i.Author != null))
            .OrderBy(i => i.Datetime).ThenBy(i => i.ItemId).Select(i => i.ItemId), ids);
    }

    [Fact]
    public async Task EditingAndDeletingTagsPreservesOtherMembershipsAndReadState()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SyndicatorContext>().UseSqlite(connection).Options;
        await using var db = new SyndicatorContext(options, new Owner("alice"));
        await db.Database.MigrateAsync();
        var service = new Services.TagService(db);
        var tags = new TagsController(db, service);
        var feeds = new FeedsController(db, service, null!);
        foreach (var name in new[] { "Books", "News" })
        {
            var created = await tags.PostTag(new Models.DTO.TagCreate { Name = name });
            Assert.IsType<CreatedAtActionResult>(created.Result);
        }
        var id = (await db.Tags.SingleAsync(t => t.Name == "Books")).Id;
        await feeds.CreateFeed(new Models.DTO.FeedCreate { Name = "My feed", Url = "https://example.org/", Tags = ["News", "Books"] });
        var feedId = (await db.Feeds.SingleAsync()).FeedId;
        db.Items.Add(new Item { FeedId = feedId, UniqueId = "one", Starred = true, Unread = false });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        await tags.PutTag(id, new Models.DTO.TagCreate { Name = "Reading", Color = "#112233" });
        db.ChangeTracker.Clear();
        Assert.Equal("#112233", (await tags.GetTag(id)).Value!.Color);
        Assert.Equal(["News", "Reading"], Assert.Single(await feeds.GetFeeds()).Tags.Order());
        await tags.DeleteTag(id);
        db.ChangeTracker.Clear();
        var feed = Assert.Single(await feeds.GetFeeds());
        Assert.Equal(["News"], feed.Tags);
        Assert.Equal(1, feed.StarredCount);
        Assert.Equal(0, feed.UnreadCount);
    }

    private sealed record Owner(string UserId) : IGetClaimsProvider
    {
        public string? Name => null;
        public string? Username => null;
    }

    internal sealed class FixtureHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            Task.FromResult(new HttpResponseMessage { Content = new StringContent(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "article.xml"))) });
    }
}
