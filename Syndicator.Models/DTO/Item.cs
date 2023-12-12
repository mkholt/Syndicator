namespace Syndicator.Models.DTO
{
    public class Item
    {
        public int ItemId { get; set; }

        public DateTime Datetime { get; set; }

        public DateTime UpdateTime { get; set; }

        public string Title { get; set; } = string.Empty;

        public string? Content { get; set; }

        public string? Link { get; set; }

        public string? Author { get; set; }

        public bool Unread { get; set; }

        public bool Starred { get; set; }

        public ItemFeed Feed { get; set; }
    }

    public enum ItemFilter
    {
        Unread,
        Starred
    }

    public enum ItemOperation
    {
        Star,
        Unstar,
        Read,
        Unread
    }

    public class ItemMarker
    {
        public ItemOperation Operation { get; set; }
    }

    public class BulkItemMarker
    {
        public ItemOperation Operation { get; set; }
        public List<int> ItemIds { get; set; } = new();
    }

    public class ItemFeed : BaseFeed
    {
        public List<BaseTag> Tags { get; set; } = new();
    }
}
