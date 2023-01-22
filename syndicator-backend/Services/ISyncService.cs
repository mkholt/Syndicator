using Syndicator.Models.DTO;

namespace Syndicator.Functions.Sync
{
    public interface ISyncService
    {
        Task<SyncStatus> SyncFeed(Feed feed);
    }
}