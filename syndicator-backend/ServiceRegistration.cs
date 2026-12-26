using Ganss.Xss;
using Syndicator.Data.Auth;
using Syndicator.Services;

namespace Syndicator.Backend;

public static class ServiceRegistration
{
    public static void AddSyndicatorServices(this IServiceCollection services)
    {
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
        services.AddSingleton<HtmlSanitizer>();
        services.AddHttpClient("feeds", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
            client.MaxResponseContentBufferSize = 10 * 1024 * 1024;
        });
    }
}
