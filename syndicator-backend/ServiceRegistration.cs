using Ganss.Xss;
using Syndicator.Data.Auth;
using Syndicator.Services;

namespace Syndicator.Backend;

public static class ServiceRegistration
{
    public static void AddSyndicatorServices(this IServiceCollection services, IConfiguration? config = null)
    {
        var schedule = config?.GetSection("FeedSync").Get<FeedSchedule>() ?? new();
        if (schedule.Concurrency is < 1 or > 64 || schedule.Active <= TimeSpan.Zero || schedule.Maximum < schedule.Active
            || schedule.Poll <= TimeSpan.Zero || schedule.Lease <= TimeSpan.Zero)
            throw new InvalidOperationException("Invalid FeedSync intervals or concurrency");
        if (config?.GetValue("FeedSync:Enabled", true) ?? true)
            services.AddHostedService<FeedSyncWorker>();
        services.AddSingleton(schedule);
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<ReaderEvents>();
        services.AddSingleton<RefreshCoordinator>();
        services.AddScoped<FeedHttp>();
        services.AddScoped<FeedParser>();
        services.AddHttpContextAccessor();
        services.AddScoped<WorkerOwner>();
        services.AddScoped<IGetClaimsProvider>(provider =>
        {
            var owner = provider.GetRequiredService<WorkerOwner>();
            return owner.UserId != null ? owner : new GetClaimsFromUser(provider.GetRequiredService<IHttpContextAccessor>());
        });
        services.AddScoped<SyncService>();
        services.AddScoped<ImageService>();
        services.AddScoped<TagService>();
        services.AddScoped<HtmlSanitizer>();
        services.AddHttpClient("feeds", client =>
        {
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Syndicator/1.0");
            client.Timeout = TimeSpan.FromSeconds(30);
            client.MaxResponseContentBufferSize = 10 * 1024 * 1024;
        }).RemoveAllLoggers().ConfigurePrimaryHttpMessageHandler(FeedHttp.Handler);
    }
}
