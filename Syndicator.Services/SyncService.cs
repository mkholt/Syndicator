using Microsoft.EntityFrameworkCore;
using Syndicator.Data;
using Syndicator.Data.Models;
using Result = Syndicator.Models.DTO.SyncStatus;

namespace Syndicator.Services;

public sealed class SyncOptions
{
    public bool RefreshImage { get; set; }
}

public sealed class FeedSchedule
{
    public int Concurrency { get; set; } = 4;
    public TimeSpan Poll { get; set; } = TimeSpan.FromMinutes(1);
    public TimeSpan Lease { get; set; } = TimeSpan.FromMinutes(3);
    public TimeSpan Active { get; set; } = TimeSpan.FromMinutes(10);
    public TimeSpan Maximum { get; set; } = TimeSpan.FromHours(6);

    public TimeSpan Delay(int exponent, bool jitter = false)
    {
        var factor = Math.Pow(2, Math.Min(30, exponent));
        var seconds = Math.Min(Maximum.TotalSeconds, Active.TotalSeconds * factor);
        return TimeSpan.FromSeconds(seconds * (jitter ? 0.8 + Random.Shared.NextDouble() * 0.2 : 1));
    }
}

public sealed class SyncService(SyndicatorContext db, FeedHttp http, FeedParser parser, ImageService images,
    TimeProvider clock, FeedSchedule schedule)
{
    public static IQueryable<Feed> Available(IQueryable<Feed> feeds, DateTime now, bool automatic)
    {
        feeds = feeds.Where(f => f.WebhookKeyHash == null);
        if (automatic)
            feeds = feeds.Where(f => !f.Disabled && (f.NextCheckUtc == null || f.NextCheckUtc <= now));
        return feeds.Where(f => (f.RetryAfterUtc == null || f.RetryAfterUtc <= now)
            && (f.LeaseUntilUtc == null || f.LeaseUntilUtc <= now));
    }

    public async Task<(Result Status, int? NewItemId)> Refresh(int id, Guid claim, bool automatic, SyncOptions? options, CancellationToken token)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var target = db.Feeds.Where(f => f.FeedId == id);
        var acquired = await Available(target, now, automatic).ExecuteUpdateAsync(s => s
            .SetProperty(f => f.ClaimId, claim).SetProperty(f => f.LeaseUntilUtc, now + schedule.Lease), token);
        if (acquired == 0)
        {
            var current = await target.SingleOrDefaultAsync(token);
            var reason = current == null ? "Not found" : current.LeaseUntilUtc > now ? "Already running" :
                current.RetryAfterUtc > now ? "Rate limited" : "Not due";
            return (new(id, current?.Name) { Error = reason, AlreadyRunning = current?.LeaseUntilUtc > now, SyncTime = clock.GetUtcNow() }, null);
        }
        var feed = await target.SingleAsync(f => f.ClaimId == claim, token);
        var response = await http.Get(new Uri(feed.URL, UriKind.Absolute), feed, token);
        List<Item> added = [];
        string? title = null;
        if (!response.Unchanged)
        {
            var (source, items) = parser.Parse(id, response.Body, token, response.FinalUri);
            feed.RootLink = FeedParser.RootLink(source, response.FinalUri);
            if (feed.AwaitingTitle) title = source.Title?.Text.Trim();
            if (feed.Icon == null || options?.RefreshImage == true)
                feed.Icon = await images.FindIcon(source, token) ?? feed.Icon;
            added = await StageItems(id, items, token);
        }
        feed.ValidatorTarget = response.Target;
        feed.ETag = response.ETag ?? (response.Unchanged ? feed.ETag : null);
        feed.LastModified = response.Modified ?? (response.Unchanged ? feed.LastModified : null);
        now = clock.GetUtcNow().UtcDateTime;
        feed.LastSuccessUtc = now;
        if (added.Count > 0) feed.LastNewItemUtc = now;
        feed.Failures = 0;
        feed.RetryAfterUtc = null;
        feed.Unchanged = added.Count > 0 ? 0 : Math.Min(30, feed.Unchanged + 1);
        feed.NextCheckUtc = now + schedule.Delay(feed.Unchanged);
        var result = await Commit(feed, claim, new SyncStatus(id, added.Count), token, title);
        // Database-generated IDs are usable only after a successful lease-checked commit.
        var newest = result.Status && !feed.Disabled ? added.MaxBy(i => (i.Datetime, i.ItemId)) : null;
        return (result, newest?.ItemId);
    }

    private async Task<List<Item>> StageItems(int id, Item[] items, CancellationToken token)
    {
        List<Item> added = [];
        foreach (var batch in items.Chunk(250))
        {
            var ids = batch.Select(i => i.UniqueId).ToArray();
            var existing = await db.Items.Where(i => i.FeedId == id && ids.Contains(i.UniqueId))
                .ToDictionaryAsync(i => i.UniqueId, token);
            foreach (var item in batch)
            {
                if (!existing.TryGetValue(item.UniqueId, out var stored))
                {
                    db.Items.Add(item);
                    added.Add(item);
                    continue;
                }
                // An older dated revision must not overwrite a newer one. RSS often
                // has no revision timestamp; accept edits on a fresh 200 response.
                if (item.UpdateTime != default && item.UpdateTime < stored.UpdateTime) continue;
                stored.Title = item.Title;
                stored.Content = item.Content;
                stored.Link = item.Link;
                stored.Author = item.Author;
                if (item.Datetime != DateTime.UnixEpoch) stored.Datetime = item.Datetime;
                if (item.UpdateTime != default) stored.UpdateTime = item.UpdateTime;
                if (stored.Metadata != item.Metadata && !SameMetadata(stored.Metadata, item.Metadata))
                    stored.Metadata = item.Metadata;
            }
        }
        return added;
    }

    private static bool SameMetadata(Models.DTO.ArticleMetadata? left, Models.DTO.ArticleMetadata? right) =>
        left != null && right != null && System.Text.Json.JsonSerializer.Serialize(left) == System.Text.Json.JsonSerializer.Serialize(right);

    public async Task<Result> RecordFailure(int id, Guid claim, Exception error, CancellationToken token)
    {
        var feed = await db.Feeds.SingleOrDefaultAsync(f => f.FeedId == id && f.ClaimId == claim, token);
        if (feed == null) return new(id, null) { Error = "Claim lost", SyncTime = clock.GetUtcNow() };
        var diagnosis = error switch
        {
            PublisherError publisher => publisher.Message,
            OperationCanceledException => "Feed request timed out",
            HttpRequestException or IOException => "Download failed or exceeded size limit",
            UriFormatException => "Invalid or disallowed URL",
            DbUpdateException => "Could not save articles",
            System.Xml.XmlException or FormatException or NotSupportedException => "Malformed or unsupported feed",
            _ => "Feed processing failed"
        };
        feed.Failures = Math.Min(30, feed.Failures + 1);
        var slow = error is PublisherError { Transient: false } or System.Xml.XmlException or FormatException or NotSupportedException;
        var now = clock.GetUtcNow().UtcDateTime;
        var next = now + schedule.Delay(feed.Failures - 1 + (slow ? 3 : 0), jitter: true);
        feed.RetryAfterUtc = (error as PublisherError)?.RetryAt?.UtcDateTime;
        if (error is PublisherError { StatusCode: System.Net.HttpStatusCode.TooManyRequests } && feed.RetryAfterUtc == null)
            feed.RetryAfterUtc = next;
        feed.NextCheckUtc = feed.RetryAfterUtc > next ? feed.RetryAfterUtc : next;
        return await Commit(feed, claim, new SyncStatus(id, diagnosis), token);
    }

    private async Task<Result> Commit(Feed feed, Guid claim, SyncStatus status, CancellationToken token, string? title = null)
    {
        status.SyncTime = clock.GetUtcNow();
        db.SyncStatuses.Add(status);
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        // SQLite holds the writer lock through commit. Roll back ALL writes unless we still own the lease.
        // Recheck under the writer lock so a rename during download wins.
        if (!string.IsNullOrEmpty(title) && await db.Feeds.AnyAsync(f => f.FeedId == feed.FeedId && f.AwaitingTitle, token))
        {
            feed.Name = title;
            feed.AwaitingTitle = false;
        }
        await db.SaveChangesAsync(token);
        var now = clock.GetUtcNow().UtcDateTime;
        var released = await db.Feeds.Where(f => f.FeedId == feed.FeedId && f.ClaimId == claim && f.LeaseUntilUtc > now)
            .ExecuteUpdateAsync(s => s.SetProperty(f => f.ClaimId, (Guid?)null)
                .SetProperty(f => f.LeaseUntilUtc, (DateTime?)null), token);
        if (released != 1) return new(feed.FeedId, feed.Name) { Error = "Claim lost", SyncTime = clock.GetUtcNow() };
        await transaction.CommitAsync(token);
        return new(feed.FeedId, feed.Name) { Status = status.Status, ItemCount = status.ItemCount,
            SyncTime = status.SyncTime, Error = status.Error };
    }
}
