using Syndicator.Data.Auth;

namespace Syndicator.Data.Models
{
    public class Feed : UserOwnedBase
    {
        public int FeedId { get; set; }

        public string Name { get; set; } = string.Empty;

        public string URL { get; set; } = string.Empty;

        public string? Icon { get; set; }

        public List<SyncStatus> Status { get; set; } = new();

        public List<Item> Items { get; } = new();

        public List<Tag> Tags { get; } = new();

        public static Feed Empty => new ();
    }
}
