using Microsoft.Data.Sqlite;
using Microsoft.Data.SqlClient;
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
    public async Task Sqlite()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await Verify(new DbContextOptionsBuilder<SyndicatorContext>()
            .UseSqlite(connection, db => db.MigrationsAssembly(typeof(FeedSyncWorker).Assembly)).Options);
    }

    private sealed class SqlServerFactAttribute : FactAttribute
    {
        public SqlServerFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TEST_SQL_SERVER")))
                Skip = "Set TEST_SQL_SERVER to exercise legacy migrations on a disposable server.";
        }
    }

    [SqlServerFact]
    public async Task SqlServerWhenConfigured()
    {
        var server = Environment.GetEnvironmentVariable("TEST_SQL_SERVER");
        var connection = new SqlConnectionStringBuilder(server) { InitialCatalog = $"SyndicatorTest_{Guid.NewGuid():N}" };
        var options = new DbContextOptionsBuilder<SyndicatorContext>().UseSqlServer(connection.ConnectionString).Options;
        await using var db = new SyndicatorContext(options, new Owner("alice"));
        try { await Verify(options); }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private static async Task Verify(DbContextOptions<SyndicatorContext> options)
    {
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
        var unread = await new ItemsController(alice).GetItems(Models.DTO.ItemFilter.Unread);
        Assert.Equal(item.Content, Assert.Single(unread.Value!).Content);
        var tags = new TagsController(alice, new Services.TagService(alice));
        var tag = Assert.Single((await tags.GetTags()).Value!);
        var tagged = (await tags.GetItems(tag.Id, null)).Value!;
        Assert.Equal(item.ItemId, Assert.Single(Assert.Single(tagged.Feeds).Items).ItemId);
        Assert.Null(await bob.Items.SingleOrDefaultAsync(i => i.ItemId == item.ItemId));
        Assert.IsType<NotFoundResult>(await new ItemsController(bob).DeleteItem(item.ItemId));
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
        Assert.Equal(0, status.SyncItemCount);
        Assert.Equal(1, (await bob.FeedStatuses.SingleAsync()).Starred);
    }

    private sealed record Owner(string UserId) : IGetClaimsProvider
    {
        public string? Name => null;
        public string? Username => null;
    }

    private sealed class FixtureHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            Task.FromResult(new HttpResponseMessage { Content = new StringContent(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "article.xml"))) });
    }
}
