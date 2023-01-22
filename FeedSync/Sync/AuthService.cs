using Azure.Core;
using Azure.Identity;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace Syndicator.Functions.Sync
{
    internal class AuthService : IAuthService
    {
        private AccessToken? _token;

        public async Task AddAuth(HttpClient httpClient, ILogger log)
        {
            try
            {
                var token = await GetToken(log);
                httpClient.DefaultRequestHeaders.Authorization = new("Bearer", token.Token);
            } catch (Exception e)
            {
                log.LogError(e, "An error occurred getting authentication token");
                throw;
            }
        }

        private async Task<AccessToken> GetToken(ILogger log)
        {
            if (_token is null || _token.Value.ExpiresOn < DateTimeOffset.UtcNow)
            {
                log.LogInformation("Authenticating");
                var creds = new DefaultAzureCredential();
                var ctx = new TokenRequestContext(new[] { "api://da9b08df-deb6-4670-9d89-609763af4b13/.default" });
                _token = await creds.GetTokenAsync(ctx);
            }

            return _token.Value;
        }
    }
}
