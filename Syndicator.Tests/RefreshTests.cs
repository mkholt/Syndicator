using System.Net;
using Microsoft.Extensions.Logging;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Syndicator.Backend;
using Syndicator.Backend.Controllers;
using Syndicator.Data;
using Syndicator.Data.Auth;
using Syndicator.Data.Models;
using Syndicator.Services;

namespace Syndicator.Tests;

public sealed class RefreshTests : IAsyncLifetime
{
    private readonly string file = Path.GetTempFileName();
    private readonly PollClock clock = new();
    private readonly TestLog log = new();

    private sealed class PollClock : FakeTimeProvider
    {
        public readonly SemaphoreSlim Sleeping = new(0);

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = base.CreateTimer(callback, state, dueTime, period);
            Sleeping.Release();
            return timer;
        }
    }

    private sealed class TestLog : ILoggerProvider, ILogger
    {
        public readonly System.Collections.Concurrent.ConcurrentQueue<string> Lines = new();
        public ILogger CreateLogger(string categoryName) => this;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error, Func<TState, Exception?, string> format)
            => Lines.Enqueue(format(state, error) + error);
        public void Dispose() { }
    }

    private readonly Handler handler = new();
    private ServiceProvider provider = null!;
    private SyndicatorContext db = null!;
    private FeedSyncWorker Worker => provider.GetRequiredService<FeedSyncWorker>();
    private SyncController Manual => new(provider.GetRequiredService<RefreshCoordinator>(), db)
    {
        ControllerContext = new() { HttpContext = new DefaultHttpContext() }
    };

    private sealed record Owner(string UserId) : IGetClaimsProvider
    {
        public string? Username => null;
        public string? Name => null;
    }

    private sealed class Handler : HttpMessageHandler
    {
        public Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Reply = (_, _) => Task.FromResult(Rss());
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) => Reply(request, token);
    }

    private static HttpResponseMessage Rss() => Xml(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "article.xml")));
    private static HttpResponseMessage Xml(string xml) => new() { Content = new StringContent(xml) };

    private ServiceProvider Services(bool enabled)
    {
        var services = new ServiceCollection();
        services.AddLogging(builder => builder.AddProvider(log));
        services.AddDbContext<SyndicatorContext>(b => b.UseSqlite($"Data Source={file};Pooling=false"));
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["FeedSync:Enabled"] = enabled.ToString()
        }).Build();
        services.AddSyndicatorServices(config);
        services.AddSingleton<TimeProvider>(clock);
        services.AddHttpClient("feeds").ConfigurePrimaryHttpMessageHandler(() => handler);
        services.AddSingleton<FeedSyncWorker>();
        return services.BuildServiceProvider(validateScopes: true);
    }

    private SyndicatorContext Database(string user) => new(new DbContextOptionsBuilder<SyndicatorContext>()
        .UseSqlite($"Data Source={file};Pooling=false").Options, new Owner(user));

    public async Task InitializeAsync()
    {
        provider = Services(false);
        db = Database("alice");
        await db.Database.MigrateAsync();
        db.Add(new Feed { URL = "https://example.org/feed" });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
    }

    public async Task DisposeAsync()
    {
        await db.DisposeAsync();
        await provider.DisposeAsync();
        File.Delete(file);
    }

    [Fact]
    public async Task MissingTitleKeepsHostnameUntilRenamed()
    {
        var feeds = new FeedsController(db, new TagService(db), null!);
        var response = await feeds.CreateFeed(new() { Url = "https://example.org/feed.json" });
        var created = Assert.IsType<Models.DTO.Feed>(Assert.IsType<CreatedAtActionResult>(response.Result).Value);
        db.ChangeTracker.Clear();
        handler.Reply = (_, _) => Task.FromResult(Xml("""
            {"version":"https://jsonfeed.org/version/1.1","home_page_url":"javascript:invalid","items":[]}
            """));
        Assert.True((await Manual.SyncFeed(created.Id)).Value!.Status);
        var synced = (await feeds.GetFeed(created.Id)).Value!;
        Assert.Equal("example.org", synced.Name);
        Assert.Null(synced.RootLink);

        await feeds.UpdateFeed(created.Id, new() { Name = "My choice" });
        handler.Reply = (_, _) => Task.FromResult(Xml("""
            {"version":"https://jsonfeed.org/version/1.1","title":"Publisher","home_page_url":"/news","items":[]}
            """));
        Assert.True((await Manual.SyncFeed(created.Id)).Value!.Status);
        var refreshed = (await feeds.GetFeed(created.Id)).Value!;
        Assert.Equal("My choice", refreshed.Name);
        Assert.Equal("https://example.org/news", refreshed.RootLink);
    }

    [Theory]
    [InlineData(null, "Publisher")]
    [InlineData("  ", "Publisher")]
    [InlineData("custom", "custom")]
    [InlineData("example.org", "example.org")]
    public async Task SubscriptionDefaultsToPublisherTitleAndStoresHomepage(string? name, string expected)
    {
        var feeds = new FeedsController(db, new TagService(db), null!);
        var response = await feeds.CreateFeed(new() { Name = name, Url = "https://example.org/news/feed" });
        var created = Assert.IsType<Models.DTO.Feed>(Assert.IsType<CreatedAtActionResult>(response.Result).Value);
        Assert.Equal(string.IsNullOrWhiteSpace(name) ? "example.org" : name, created.Name);
        db.ChangeTracker.Clear();

        handler.Reply = (_, _) => Task.FromResult(Xml("""
            <feed xmlns="http://www.w3.org/2005/Atom">
              <title> Publisher </title><link rel="self" href="feed"/><link href="../home"/>
            </feed>
            """));
        Assert.True((await Manual.SyncFeed(created.Id)).Value!.Status);
        var synced = (await feeds.GetFeed(created.Id)).Value!;
        Assert.Equal(expected, synced.Name);
        Assert.Equal("https://example.org/home", synced.RootLink);
        Assert.Equal(created.Url, synced.Url);

        handler.Reply = (_, _) => Task.FromResult(Xml("""
            <rss version="2.0"><channel><title>Changed</title><link>https://publisher.org/</link></channel></rss>
            """));
        Assert.True((await Manual.SyncFeed(created.Id)).Value!.Status);
        var refreshed = (await feeds.GetFeed(created.Id)).Value!;
        Assert.Equal(expected, refreshed.Name);
        Assert.Equal("https://publisher.org/", refreshed.RootLink);
    }

    [Fact]
    public async Task FeedIconsAreBoundedAndReencodedIncludingOldRows()
    {
        using var scope = provider.CreateScope();
        var images = scope.ServiceProvider.GetRequiredService<ImageService>();
        static byte[] Picture(int width, int height)
        {
            using var image = new SkiaSharp.SKBitmap(width, height);
            using var data = image.Encode(SkiaSharp.SKEncodedImageFormat.Jpeg, 90);
            return data.ToArray();
        }
        var body = Picture(300, 150);
        handler.Reply = (_, _) => Task.FromResult(new HttpResponseMessage
        {
            Content = new ByteArrayContent(body) { Headers = { ContentType = new MediaTypeHeaderValue("image/jpeg") } }
        });
        var source = new System.ServiceModel.Syndication.SyndicationFeed { ImageUrl = new Uri("https://example.org/icon") };
        var stored = await images.FindIcon(source, default);
        Assert.NotNull(stored);
        var png = images.LoadImage(stored);
        Assert.NotNull(png);
        Assert.Equal(png, images.LoadImage("image/jpeg;" + Convert.ToBase64String(body)));
        using var codec = SkiaSharp.SKCodec.Create(new MemoryStream(png));
        Assert.Equal(SkiaSharp.SKEncodedImageFormat.Png, codec.EncodedFormat);
        Assert.Equal((128, 64), (codec.Info.Width, codec.Info.Height));
        var feed = await db.Feeds.SingleAsync();
        feed.Icon = stored;
        await db.SaveChangesAsync();
        var controller = new FeedsController(db, new TagService(db), images)
        {
            ControllerContext = new() { HttpContext = new DefaultHttpContext() }
        };
        var file = Assert.IsType<FileContentResult>((await controller.GetFeedIcon(feed.FeedId)).Result);
        Assert.Equal("image/png", file.ContentType);
        Assert.Equal(png, file.FileContents);
        Assert.Contains("sandbox", controller.Response.Headers.ContentSecurityPolicy.ToString());

        foreach (var invalid in new[] { "not an image"u8.ToArray(), Picture(2049, 1), Picture(1600, 1600), new byte[524289] })
        {
            body = invalid;
            Assert.Null(await images.FindIcon(source, default));
        }
    }

    [Fact]
    public async Task PodcastFieldsReachReaderWithoutFetchingMedia()
    {
        var requests = new List<string>();
        handler.Reply = (request, _) =>
        {
            requests.Add(request.RequestUri!.AbsolutePath);
            return Task.FromResult(Xml("""
                <rss version="2.0" xmlns:itunes="http://www.itunes.com/dtds/podcast-1.0.dtd">
                  <channel><itunes:author>Host</itunes:author><item>
                    <guid isPermaLink="false">ep2</guid><title>The second show</title>
                    <itunes:season>1</itunes:season><itunes:episode>2</itunes:episode>
                    <itunes:duration>01:25</itunes:duration><itunes:explicit>yes</itunes:explicit>
                    <enclosure url="audio.mp3" type="audio/mpeg" length="2048"/>
                  </item></channel>
                </rss>
                """));
        };
        Assert.Equal(1, (await Manual.SyncFeed(1)).Value!.ItemCount);
        Assert.Equal("/feed", Assert.Single(requests));
        var item = Assert.Single((await new ItemsController(db, provider.GetRequiredService<ReaderEvents>()).GetItems()).Value!.Items);
        Assert.Equal("Host", item.Author);
        Assert.Equal(1, item.Metadata!.Season);
        Assert.Equal(2, item.Metadata.Episode);
        Assert.True(item.Metadata.Explicit);
        var audio = Assert.Single(item.Metadata.Attachments);
        Assert.Equal("https://example.org/audio.mp3", audio.Url);
        Assert.Equal(85, audio.DurationSeconds);
    }

    [Fact]
    public async Task JsonFeed10SyncsAndRejectsPartialInvalidUpdates()
    {
        const string json = """
            {"version":"https://jsonfeed.org/version/1","title":"News","author":{"name":"Reporter"},
             "items":[{"id":"story","content_text":"First","date_modified":"2026-02-04T03:00:00Z"}]}
            """;
        handler.Reply = (_, _) => Task.FromResult(new HttpResponseMessage
        {
            Content = new StringContent(json, System.Text.Encoding.UTF8, "application/feed+json")
        });
        Assert.Equal(1, (await Manual.SyncFeed(1)).Value!.ItemCount);
        handler.Reply = (_, _) => Task.FromResult(Xml(json.Replace("First", "Changed").Replace("]}", ",{ }] }")));
        Assert.Equal("Malformed or unsupported feed", (await Manual.SyncFeed(1)).Value!.Error);
        var item = await db.Items.SingleAsync();
        Assert.Equal("First", item.Content);
        Assert.Equal("Reporter", item.Author);
        Assert.Equal(item.Datetime, item.UpdateTime);
        Assert.Equal(2026, item.Datetime.Year);
    }

    [Fact]
    public async Task CorrectionsRefreshPublisherFieldsWithoutChangingReaderStateOrCounts()
    {
        var revision = 1;
        handler.Reply = (_, _) => Task.FromResult(Xml($"""
            <feed xmlns="http://www.w3.org/2005/Atom">
              <entry><id>story</id><title>Revision {revision}</title>
                <published>2024-01-01T00:00:00Z</published><updated>2024-01-0{revision}T12:00:00Z</updated>
                <category term="Tag {revision}"/><content>Body {revision}</content>
                <link rel="enclosure" type="audio/mpeg" href="/episode{revision}.mp3"/>
              </entry>
            </feed>
            """));
        Assert.Equal(1, (await Manual.SyncFeed(1)).Value!.ItemCount);
        var item = await db.Items.SingleAsync();
        item.Unread = false;
        item.Starred = true;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        revision = 2;
        Assert.Equal(0, (await Manual.SyncFeed(1)).Value!.ItemCount);
        revision = 1;
        Assert.Equal(0, (await Manual.SyncFeed(1)).Value!.ItemCount);
        var updated = await db.Items.SingleAsync();
        Assert.Equal(item.ItemId, updated.ItemId);
        Assert.Equal("Revision 2", updated.Title);
        Assert.Equal("Body 2", updated.Content);
        Assert.Equal("Tag 2", Assert.Single(updated.Metadata!.Categories));
        var page = (await new ItemsController(db, provider.GetRequiredService<ReaderEvents>()).GetItems()).Value!;
        Assert.Equal("Tag 2", Assert.Single(Assert.Single(page.Items).Metadata!.Categories));
        Assert.Equal("https://example.org/episode2.mp3", Assert.Single(updated.Metadata.Attachments).Url);
        Assert.False(updated.Unread);
        Assert.True(updated.Starred);
    }

    [Fact]
    public async Task RssEditsWithoutRevisionDatesAreApplied()
    {
        Assert.Equal(1, (await Manual.SyncFeed(1)).Value!.ItemCount);
        handler.Reply = (_, _) => Task.FromResult(Xml("""
            <rss version="2.0"><channel><item><guid isPermaLink="false">sample-1</guid>
            <title>Correction</title><description>Changed</description></item></channel></rss>
            """));
        Assert.Equal(0, (await Manual.SyncFeed(1)).Value!.ItemCount);
        var item = await db.Items.SingleAsync();
        Assert.Equal("Changed", item.Content);
        Assert.Equal(2024, item.Datetime.Year);
    }

    [Fact]
    public async Task RelativeArticleLinkUsesFinalFeedLocation()
    {
        handler.Reply = (request, _) => Task.FromResult(request.RequestUri!.AbsolutePath switch
        {
            "/feed" => new HttpResponseMessage(HttpStatusCode.Redirect)
            {
                Headers = { Location = new Uri("https://publisher.example/news/feed.xml") }
            },
            "/news/feed.xml" => Xml("""
                <feed xmlns="http://www.w3.org/2005/Atom">
                  <entry><id>article</id><link rel="self" href="api/1"/>
                    <link rel="alternate" type="text/html" href="story"/></entry>
                </feed>
                """),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound)
        });
        Assert.Equal(1, (await Manual.SyncFeed(1)).Value!.ItemCount);
        Assert.Equal("https://publisher.example/news/story", (await db.Items.SingleAsync()).Link);
    }

    [Fact]
    public async Task HostedWorkerChecksTwiceAnd304DoesNotParse()
    {
        var calls = 0;
        var conditional = false;
        var modified = clock.GetUtcNow();
        handler.Reply = (req, _) =>
        {
            if (Interlocked.Increment(ref calls) == 1)
            {
                var first = Rss();
                first.Headers.ETag = new("\"one\"");
                first.Content.Headers.LastModified = modified;
                return Task.FromResult(first);
            }
            conditional = req.Headers.IfNoneMatch.ToString() == "\"one\"" && req.Headers.IfModifiedSince == modified;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotModified) { Content = new StringContent("not XML") });
        };
        await using var host = Services(true);
        var worker = Assert.Single(host.GetServices<IHostedService>());
        await worker.StartAsync(default);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        try
        {
            // Advance only while the hosted loop is sleeping, never during a lease.
            await clock.Sleeping.WaitAsync(limit.Token);
            clock.Advance(TimeSpan.FromMinutes(9));
            await clock.Sleeping.WaitAsync(limit.Token);
            Assert.Equal(1, calls);
            clock.Advance(TimeSpan.FromMinutes(1));
            await clock.Sleeping.WaitAsync(limit.Token);
        }
        finally { await worker.StopAsync(default); }
        Assert.Contains(log.Lines, line => line.Contains("Success, 1 new items in ") && line.Contains("ms"));
        Assert.DoesNotContain(log.Lines, line => line.Contains("example.org") || line.Contains("formatted"));
        Assert.True(conditional);
        Assert.Equal(2, calls);
        var feed = await db.Feeds.SingleAsync();
        Assert.Equal("\"one\"", feed.ETag);
        Assert.True(feed.LastSuccessUtc >= feed.LastNewItemUtc?.AddMinutes(10));
        Assert.Equal(TimeSpan.FromMinutes(20), feed.NextCheckUtc - feed.LastSuccessUtc);
        Assert.Equal(0, (await db.FeedStatuses.SingleAsync()).SyncItemCount);
        Assert.Single(await db.Items.ToListAsync());
    }

    [Fact]
    public async Task DisablingHidesFeedAndPausesWorkerWithoutLosingSavedArticles()
    {
        var feeds = new FeedsController(db, new TagService(db), null!);
        await feeds.AddTag(1, ["News"]);
        var tagId = (await db.Tags.SingleAsync()).Id;
        db.Items.Add(new Item { FeedId = 1, UniqueId = "saved", Starred = true, Content = "Saved article" });
        await db.SaveChangesAsync();
        await using var bob = Database("bob");
        var other = new FeedsController(bob, new TagService(bob), null!);
        Assert.IsType<NotFoundResult>(await other.UpdateFeed(1, new() { Disabled = true }));
        Assert.False(Assert.Single(await feeds.GetFeeds()).Disabled);

        await feeds.UpdateFeed(1, new() { Disabled = true });
        await feeds.UpdateFeed(1, new() { Name = "Archived" });
        db.ChangeTracker.Clear();
        await Worker.RunOnce(default);
        Assert.Empty(await db.SyncStatuses.ToListAsync());
        Assert.Empty(await feeds.GetFeeds());
        Assert.True(Assert.Single(await feeds.GetFeeds(includeDisabled: true)).Disabled);
        Assert.True((await feeds.GetFeed(1)).Value!.Disabled);
        var items = new ItemsController(db, provider.GetRequiredService<ReaderEvents>());
        Assert.Empty((await items.GetItems()).Value!.Items);
        Assert.Empty((await items.GetItems(tagId: tagId)).Value!.Items);
        var saved = Assert.Single((await feeds.GetItems(1)).Value!.Items);
        Assert.Equal("Saved article", saved.Content);
        Assert.True(saved.Starred);

        await feeds.UpdateFeed(1, new() { Disabled = false });
        Assert.Equal(["News"], Assert.Single(await feeds.GetFeeds()).Tags);
        Assert.Equal(saved.ItemId, Assert.Single((await items.GetItems(tagId: tagId)).Value!.Items).ItemId);
        await Worker.RunOnce(default);
        Assert.Single(await db.SyncStatuses.ToListAsync());
    }

    [Fact]
    public async Task DisabledSchedulingStillAllowsOwnerOnlyManualReplayAndFailedIcon()
    {
        Assert.Empty(provider.GetServices<IHostedService>());
        await using var bob = Database("bob");
        bob.Add(new Feed { URL = "https://example.org/feed" });
        await bob.SaveChangesAsync();
        await db.Feeds.ExecuteUpdateAsync(s => s.SetProperty(f => f.Disabled, true));
        await Worker.RunOnce(default);
        Assert.Empty(await db.Items.ToListAsync());
        Assert.IsType<NotFoundResult>((await Manual.SyncFeed(2)).Result);
        handler.Reply = (req, _) => req.RequestUri!.AbsolutePath == "/feed"
            ? Task.FromResult(Xml(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "atom.xml"))))
            : throw new HttpRequestException();
        Assert.Equal(3, Assert.Single(await Manual.SyncAll()).ItemCount);
        var item = await db.Items.SingleAsync(i => i.UniqueId == "stable");
        Assert.Equal("First", item.Title);
        item.Unread = false;
        item.Starred = true;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        Assert.Equal(0, (await Manual.SyncFeed(1)).Value!.ItemCount);
        var replay = await db.Items.SingleAsync(i => i.UniqueId == "stable");
        Assert.True(replay.Starred);
        Assert.False(replay.Unread);
        Assert.Single(await bob.SyncStatuses.ToListAsync());
        Assert.Single(await bob.Items.ToListAsync());
    }

    [Fact]
    public async Task ActiveClaimRejectsManualAndLateResultCannotOverwriteReplacement()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        handler.Reply = async (_, ct) =>
        {
            entered.SetResult();
            await release.Task.WaitAsync(ct);
            var stale = Xml("<rss version='2.0'><channel><item><title>Late</title></item></channel></rss>");
            stale.Headers.ETag = new("\"stale\"");
            return stale;
        };
        var first = Worker.RunOnce(default);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.True((await Manual.SyncFeed(1)).Value!.AlreadyRunning);
        clock.Advance(TimeSpan.FromMinutes(4));
        handler.Reply = (_, _) => Task.FromResult(Rss());
        await using var restart = Services(true);
        await restart.GetRequiredService<FeedSyncWorker>().RunOnce(default);
        release.SetResult();
        await first;
        Assert.Equal("sample-1", (await db.Items.SingleAsync()).UniqueId);
        Assert.Null((await db.Feeds.SingleAsync()).ETag);
        Assert.True((await db.SyncStatuses.SingleAsync()).Status);
    }

    [Fact]
    public async Task FailedInsertRollsBackAndUrlEditClearsValidators()
    {
        handler.Reply = (_, _) =>
        {
            var response = Rss();
            response.Headers.ETag = new("\"v1\"");
            response.Content.Headers.LastModified = clock.GetUtcNow();
            return Task.FromResult(response);
        };
        await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER fail BEFORE INSERT ON Items BEGIN SELECT RAISE(ABORT,'fixture'); END;");
        await Worker.RunOnce(default);
        Assert.False((await db.SyncStatuses.SingleAsync()).Status);
        Assert.Empty(await db.Items.ToListAsync());
        Assert.Null((await db.Feeds.AsNoTracking().SingleAsync()).ETag);
        await db.Database.ExecuteSqlRawAsync("DROP TRIGGER fail");
        Assert.True((await Manual.SyncFeed(1)).Value!.Status);
        var feed = await db.Feeds.SingleAsync();
        Assert.NotNull(feed.ETag);
        feed.URL += "2";
        await db.SaveChangesAsync();
        await db.Entry(feed).ReloadAsync();
        Assert.Null(feed.ETag);
        Assert.Null(feed.LastModified);
        Assert.Null(feed.NextCheckUtc);
    }

    [Theory]
    [InlineData("cf-mitigated", "challenge", "browser challenge")]
    [InlineData("WWW-Authenticate", "Basic realm=secret", "requested authentication")]
    [InlineData("X-Other", "secret", "HTML instead of a feed")]
    public async Task ForbiddenRecordsOnlySafeSignals(string header, string value, string expected)
    {
        handler.Reply = (request, _) =>
        {
            Assert.Equal("Syndicator/1.0", request.Headers.UserAgent.ToString());
            if (request.RequestUri!.AbsolutePath == "/feed")
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Redirect)
                    { Headers = { Location = new Uri("https://example.org/blocked?key=secret") } });
            var response = new HttpResponseMessage(HttpStatusCode.Forbidden)
                { Content = new StringContent("secret", null, "text/html"), ReasonPhrase = "secret" };
            response.Headers.Add(header, value);
            return Task.FromResult(response);
        };
        var result = (await Manual.SyncFeed(1)).Value!;
        Assert.False(result.Status);
        Assert.Contains("HTTP 403 Forbidden after a redirect", result.Error);
        Assert.Contains(expected, result.Error);
        Assert.DoesNotContain("secret", result.Error);
        Assert.Equal(result.Error, (await db.SyncStatuses.SingleAsync()).Error);
    }

    [Fact]
    public async Task FailuresAreIsolatedAndRetryAfterAppliesToManualToo()
    {
        foreach (var path in new[] { "timeout", "broken", "good" }) db.Add(new Feed { URL = "https://example.org/" + path });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        handler.Reply = (req, _) => Task.FromResult(req.RequestUri!.AbsolutePath switch
        {
            "/timeout" => throw new TaskCanceledException(),
            "/broken" => Xml("<bad"),
            "/feed" => new HttpResponseMessage(HttpStatusCode.TooManyRequests)
                { Headers = { RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromHours(2)) } },
            _ => Rss()
        });
        await Worker.RunOnce(default);
        Assert.Single(await db.Items.ToListAsync());
        Assert.Equal(3, await db.Feeds.CountAsync(f => f.Failures == 1));
        Assert.Equal("Rate limited", (await Manual.SyncFeed(1)).Value!.Error);
        handler.Reply = (_, _) => Task.FromResult(Rss());
        clock.Advance(TimeSpan.FromMinutes(11));
        await Worker.RunOnce(default);
        Assert.Equal(2, await db.Items.CountAsync());
        clock.Advance(TimeSpan.FromHours(2));
        await Worker.RunOnce(default);
        Assert.Equal(4, await db.Items.CountAsync());
        Assert.All(await db.Feeds.ToListAsync(), f => Assert.Equal(0, f.Failures));
    }

    [Fact]
    public async Task CancellationLeavesExpiringClaimWithoutFailure()
    {
        using var cancel = new CancellationTokenSource();
        handler.Reply = (_, ct) =>
        {
            cancel.Cancel();
            return Task.FromCanceled<HttpResponseMessage>(ct);
        };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Worker.RunOnce(cancel.Token));
        Assert.Empty(await db.SyncStatuses.ToListAsync());
        Assert.Equal(0, (await db.Feeds.AsNoTracking().SingleAsync()).Failures);
        clock.Advance(TimeSpan.FromMinutes(4));
        handler.Reply = (_, _) => Task.FromResult(Rss());
        await Worker.RunOnce(default);
        Assert.True((await db.SyncStatuses.SingleAsync()).Status);
    }

    [Fact]
    public async Task RedirectsAndResponsesAreBounded()
    {
        int requests = 0;
        handler.Reply = (_, _) =>
        {
            requests++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Redirect)
                { Headers = { Location = new Uri("http://127.0.0.1/private") } });
        };
        Assert.False((await Manual.SyncFeed(1)).Value!.Status);
        Assert.Equal(1, requests);
        handler.Reply = (_, _) => Task.FromResult(Xml("<rss version='2.0'><channel/>" + new string(' ', 10 * 1024 * 1024) + "</rss>"));
        Assert.Contains("size limit", (await Manual.SyncFeed(1)).Value!.Error);
    }

    [Fact]
    public async Task InitialSchemaCanBeRecreatedAndReportsFeedStatus()
    {
        await db.Database.MigrateAsync("0");
        await db.Database.MigrateAsync();
        db.Add(new Feed { URL = "https://example.org/feed" });
        await db.SaveChangesAsync();
        await Worker.RunOnce(default);
        var status = await db.FeedStatuses.SingleAsync();
        Assert.True(status.SyncStatus);
        Assert.Equal(1, status.ItemCount);
    }

    [Fact]
    public async Task InitialSchemaEnforcesArticleIdentityPerFeed()
    {
        var second = new Feed { URL = "https://example.org/second" };
        second.Items.Add(new Item { UniqueId = "id" });
        db.Add(second);
        db.Add(new Item { FeedId = 1, UniqueId = "id" });
        await db.SaveChangesAsync();
        db.Add(new Item { FeedId = 1, UniqueId = "id" });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task SharedLimitBoundsParallelDownloadsAcrossEntryPoints()
    {
        provider.GetRequiredService<FeedSchedule>().Concurrency = 2;
        db.AddRange(new Feed { URL = "https://example.org/second" },
            new Feed { URL = "https://example.org/third", Disabled = true });
        await db.SaveChangesAsync();
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = 0;
        handler.Reply = async (_, ct) =>
        {
            if (Interlocked.Increment(ref started) == 2) ready.SetResult();
            await release.Task.WaitAsync(ct);
            return Rss();
        };
        var cycle = Worker.RunOnce(default);
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.True((await Manual.SyncFeed(1)).Value!.AlreadyRunning);
        var third = Manual.SyncFeed(3);
        Assert.Equal(2, started);
        release.SetResult();
        await cycle;
        Assert.True((await third).Value!.Status);
        Assert.Equal(3, await db.Items.CountAsync());
    }

    [Fact]
    public async Task RepeatedServerErrorBacksOffToCapAndRecovers()
    {
        provider.GetRequiredService<FeedSchedule>().Maximum = TimeSpan.FromMinutes(30);
        handler.Reply = (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        foreach (var minutes in new[] { 10, 20, 30, 30 })
        {
            await Worker.RunOnce(default);
            var feed = await db.Feeds.AsNoTracking().SingleAsync();
            var delay = feed.NextCheckUtc!.Value - clock.GetUtcNow().UtcDateTime;
            Assert.InRange(delay.TotalMinutes, minutes * 0.8, minutes);
            clock.Advance(delay);
        }
        handler.Reply = (_, _) => Task.FromResult(Rss());
        await Worker.RunOnce(default);
        var recovered = await db.Feeds.SingleAsync();
        Assert.Equal(0, recovered.Failures);
        Assert.Equal(TimeSpan.FromMinutes(10), recovered.NextCheckUtc - recovered.LastNewItemUtc);
    }
}
