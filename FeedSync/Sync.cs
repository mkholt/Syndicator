using System;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Microsoft.Azure.WebJobs;
using Microsoft.Extensions.Logging;
using Syndicator.Functions.Sync;
using Syndicator.Models.DTO;

namespace FeedSync
{
    public class Sync
    {
        private readonly HttpClient _client;
        private readonly IAuthService _authService;

        public Sync(IHttpClientFactory httpClientFactory, IAuthService authService)
        {
            _client = httpClientFactory.CreateClient();
            _authService = authService;
        }


        [FunctionName("Sync")]
        public async Task Run([TimerTrigger("0 */10 * * * *", RunOnStartup = true)]TimerInfo myTimer, ILogger log)
        {
            log.LogInformation($"{nameof(Sync)} function executed at: {DateTime.Now}");

            await _authService.AddAuth(_client, log);
            log.LogInformation("Got token, triggering sync");
            var resp = await _client.PutAsync("https://localhost:5001/api/sync", null);
            if (resp.IsSuccessStatusCode)
            {
                log.LogInformation("Sync started");
            } else
            {
                log.LogError("Sync failed: " + resp.StatusCode + " " + (await resp.Content?.ReadAsStringAsync()));
            }
        }
    }
}
