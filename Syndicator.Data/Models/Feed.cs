namespace Syndicator.Data.Models
{
    public class Feed : IUserOwned
    {
        public int FeedId { get; set; }

        public int UserId { get; set; }

        public User User { get; set; }

        public string Name { get; set; }

        public string URL { get; set; }

        public string? Icon { get; set; }

        public List<SyncStatus> Status { get; set; } = new();

        public List<Item> Items { get; } = new();

        public List<Tag> Tags { get; } = new();
    }
}
