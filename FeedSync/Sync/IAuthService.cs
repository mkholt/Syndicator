using Microsoft.Extensions.Logging;
using System.Net.Http;
using System.Threading.Tasks;

namespace Syndicator.Functions.Sync
{
    public interface IAuthService
    {
        Task AddAuth(HttpClient httpClient, ILogger log);
    }
}