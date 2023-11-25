namespace Syndicator.Models.DTO
{
    public class SyncStatus
    {
        public int FeedId { get; set; }

        public string Feed { get; set; }

        public bool Status { get; set; }

        public int? ItemCount { get; set; }

        public string? Error { get; set; }

        public DateTimeOffset SyncTime { get; set; } = DateTimeOffset.Now;

        public SyncStatus(int feedId, string? feed)
        {
            FeedId = feedId;
            Feed = feed ?? string.Empty;
        }

        public SyncStatus(int feedId, string? feed, int itemCount) : this(feedId, feed)
        {
            Status = true;
            ItemCount = itemCount;
        }

        public SyncStatus(int feedId, string? feed, string? error) : this(feedId, feed)
        {
            Status = false;
            Error = error;
        }
    }
}
