using Syndicator.Models.DTO;

namespace Syndicator.Backend.Services
{
    public interface ISyncService
    {
        Task<SyncStatus> SyncFeed(Feed feed);
    }
}