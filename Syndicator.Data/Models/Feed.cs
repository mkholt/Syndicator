using Syndicator.Data.Auth;

namespace Syndicator.Data.Models
{
    public class Feed : FeedBase
    {       
        public List<SyncStatus> Status { get; set; } = [];

        public List<Item> Items { get; } = [];

        public List<Tag> Tags { get; } = [];
    }
}
