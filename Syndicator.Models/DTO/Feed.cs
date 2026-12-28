namespace Syndicator.Models.DTO
{
    public class BaseFeed
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    public class FeedCreate
    {
        public string? Name { get; set; }

        public string? Url { get; set; }

        public List<string> Tags { get; set; } = [];
    }

    public class FeedUpdate
    {
        public string? Name { get; set; }
        public string? Url { get; set; }
        public List<string>? Tags { get; set; }
        public bool? Disabled { get; set; }
    }

    public class Feed : TagFeed
    {
        public string? Url { get; set; }

        public string? RootLink { get; set; }

        public bool Disabled { get; set; }

        public bool HasIcon { get; set; }

        public int ItemCount { get; set; }

        public int UnreadCount { get; set; }

        public int StarredCount { get; set; }

        public List<string> Tags { get; set; } = [];

        public SyncStatus? Status { get; set; }
    }
}
