using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Azure.Core;
using Azure.Identity;
using Microsoft.Azure.WebJobs;
using Microsoft.Azure.WebJobs.Host;
using Microsoft.Extensions.Logging;
using Syndicator.Models.DTO;

namespace FeedSync
{
    public class Sync
    {
        private readonly HttpClient _client;

        public Sync(IHttpClientFactory httpClientFactory)
        {
            _client = httpClientFactory.CreateClient();
        }


        [FunctionName("Sync")]
        public async Task Run([TimerTrigger("0 */10 * * * *", RunOnStartup = true)]TimerInfo myTimer, ILogger log)
        {
            log.LogInformation($"{nameof(Sync)} function executed at: {DateTime.Now}");

            log.LogInformation("Authenticating");
            var creds = new DefaultAzureCredential();
            var ctx = new TokenRequestContext(new[] { "api://da9b08df-deb6-4670-9d89-609763af4b13/.default" });
            var token = await creds.GetTokenAsync(ctx);

            log.LogInformation("Got token, getting feeds");
            _client.DefaultRequestHeaders.Authorization = new("Bearer", token.ToString());
            var feeds = await _client.GetFromJsonAsync<Feed[]>("https://localhost:5001/api/feeds");

            log.LogInformation($"Found {feeds.Length} feeds");
        }
    }
}
