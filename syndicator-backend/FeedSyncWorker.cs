using Microsoft.EntityFrameworkCore;
using Syndicator.Data;
using Syndicator.Data.Auth;
using Syndicator.Services;

namespace Syndicator.Backend;

// Only populated in an independent worker scope, never from request input.
public sealed class WorkerOwner : IGetClaimsProvider
{
    public string? UserId { get; internal set; }
    public string? Name => null;
    public string? Username => null;
}

public sealed class FeedSyncWorker(IServiceScopeFactory scopes, RefreshCoordinator refresh,
    TimeProvider clock, FeedSchedule schedule, ILogger<FeedSyncWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunOnce(stoppingToken);
            }
            catch (Exception) when (!stoppingToken.IsCancellationRequested)
            {
                log.LogError("Feed discovery failed; retrying next cycle");
            }
            await Task.Delay(schedule.Poll, clock, stoppingToken);
        }
    }

    public async Task RunOnce(CancellationToken token)
    {
        await using var discovery = scopes.CreateAsyncScope();
        var context = discovery.ServiceProvider.GetRequiredService<SyndicatorContext>();
        // Only discover keys across owners. Re-read the feed with normal filters enabled.
        var keys = await SyncService.Available(context.Feeds.IgnoreQueryFilters(), clock.GetUtcNow().UtcDateTime, true)
            .Where(f => f.OwnedBy != "")
            .Select(f => new { f.OwnedBy, f.FeedId }).ToListAsync(token);
        await refresh.Batch(keys.Select(k => (k.OwnedBy, k.FeedId)), true, null, token);
    }
}
