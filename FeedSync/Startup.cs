using Microsoft.Azure.Functions.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Syndicator.Functions.Sync;

[assembly: FunctionsStartup(typeof(FeedSync.Startup))]

namespace FeedSync
{
    public class Startup : FunctionsStartup
    {
        public override void Configure(IFunctionsHostBuilder builder)
        {
            builder.Services.AddHttpClient();
            builder.Services.AddScoped<IAuthService, AuthService>();
        }
    }
}