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

public sealed class FeedSyncWorker(IServiceScopeFactory scopes, ILogger<FeedSyncWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunOnce(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                log.LogError(ex, "Feed discovery failed; retrying next cycle");
            }
            await Task.Delay(TimeSpan.FromMinutes(10), stoppingToken);
        }
    }

    public async Task RunOnce(CancellationToken token)
    {
        await using var discovery = scopes.CreateAsyncScope();
        var context = discovery.ServiceProvider.GetRequiredService<SyndicatorContext>();
        // Only discover keys across owners. Re-read the feed with normal filters enabled.
        var keys = await context.Feeds.IgnoreQueryFilters().Where(f => f.OwnedBy != "")
            .Select(f => new { f.OwnedBy, f.FeedId }).ToListAsync(token);
        foreach (var key in keys)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var services = scope.ServiceProvider;
                services.GetRequiredService<WorkerOwner>().UserId = key.OwnedBy;
                var db = services.GetRequiredService<SyndicatorContext>();
                var feed = await db.Feeds.SingleOrDefaultAsync(f => f.FeedId == key.FeedId, token);
                if (feed != null)
                    await services.GetRequiredService<SyncService>().SyncFeed(feed, token: token);
            }
            catch (Exception ex) when (!token.IsCancellationRequested)
            {
                log.LogError(ex, "Failed to synchronize feed {FeedId}", key.FeedId);
            }
        }
    }
}
