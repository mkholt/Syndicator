using System.Collections.Concurrent;
using Syndicator.Models.DTO;
using Microsoft.EntityFrameworkCore;
using Syndicator.Data;
using Syndicator.Services;

namespace Syndicator.Backend;

public sealed class RefreshCoordinator(IServiceScopeFactory scopes, FeedSchedule schedule, TimeProvider clock,
    ILogger<RefreshCoordinator> log, ReaderEvents events)
{
    private readonly SemaphoreSlim slots = new(schedule.Concurrency);

    internal async Task<SyncStatus[]> Batch(IEnumerable<(string Owner, int Id)> feeds, bool automatic,
        SyncOptions? options, CancellationToken token)
    {
        var keys = feeds.ToArray();
        var results = new SyncStatus[keys.Length];
        // A manual sync-all or worker cycle may span many feeds and readers. Notify each
        // reader once, including already committed arrivals if the batch is cancelled.
        var batch = new ConcurrentDictionary<string, Arrivals>();
        try
        {
            await Parallel.ForEachAsync(Enumerable.Range(0, keys.Length), new ParallelOptions
            {
                MaxDegreeOfParallelism = schedule.Concurrency, CancellationToken = token
            }, async (i, ct) => results[i] = await Run(keys[i].Owner, keys[i].Id, automatic, options, ct, batch));
        }
        finally
        {
            foreach (var (owner, arrivals) in batch) events.Publish(owner, arrivals);
        }
        return results;
    }

    internal async Task<SyncStatus> Run(string owner, int id, bool automatic, SyncOptions? options, CancellationToken token,
        ConcurrentDictionary<string, Arrivals>? batch = null)
    {
        var started = clock.GetTimestamp();
        var acquired = false;
        SyncStatus? result = null;
        try
        {
            // Do not queue a second manual request behind its own active refresh.
            if (!automatic && slots.CurrentCount == 0)
            {
                await using var check = OwnerScope(owner);
                var db = check.ServiceProvider.GetRequiredService<SyndicatorContext>();
                var now = clock.GetUtcNow();
                var busy = await db.Feeds.Where(f => f.FeedId == id && f.LeaseUntilUtc > now.UtcDateTime)
                    .Select(f => f.Name).SingleOrDefaultAsync(token);
                if (busy != null)
                    return result = new(id, busy) { AlreadyRunning = true, Error = "Already running", SyncTime = now };
            }
            await slots.WaitAsync(token);
            acquired = true;
            var refreshed = await Execute(owner, id, automatic, options, token);
            result = refreshed.Status;
            if (refreshed.NewItemId is int itemId && result.ItemCount is > 0)
            {
                var arrivals = new Arrivals(itemId, result.ItemCount.Value);
                if (batch == null) events.Publish(owner, arrivals);
                else batch.AddOrUpdate(owner, arrivals, (_, previous) => previous.Merge(arrivals));
            }
            return result;
        }
        catch (Exception) when (!token.IsCancellationRequested)
        {
            // Even an unavailable status store must not terminate the batch. Let the lease expire.
            return result = new(id, null) { Error = "Could not record refresh", SyncTime = clock.GetUtcNow() };
        }
        finally
        {
            if (acquired) slots.Release();
            log.LogInformation("Feed {Id}: {Outcome}, {Items} new items in {Duration} ms", id,
                result == null ? "Cancelled" : result.Error ?? "Success", result?.ItemCount ?? 0,
                clock.GetElapsedTime(started).TotalMilliseconds);
        }
    }

    private async Task<(SyncStatus Status, int? NewItemId)> Execute(string owner, int id, bool automatic, SyncOptions? options, CancellationToken token)
    {
        var claim = Guid.NewGuid();
        try
        {
            await using var scope = OwnerScope(owner);
            return await scope.ServiceProvider.GetRequiredService<SyncService>().Refresh(id, claim, automatic, options, token);
        }
        catch (Exception error) when (!token.IsCancellationRequested)
        {
            await using var clean = OwnerScope(owner);
            return (await clean.ServiceProvider.GetRequiredService<SyncService>().RecordFailure(id, claim, error, token), null);
        }
    }

    private AsyncServiceScope OwnerScope(string owner)
    {
        var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<WorkerOwner>().UserId = owner;
        return scope;
    }
}
