namespace Syndicator.Data.Models
{
    public class SyncStatus
    {
        public SyncStatus()
        {

        }

        public SyncStatus(int feedId, string error)
        {
            FeedId = feedId;
            Status = false;
            Error = error;
        }

        public SyncStatus(int feedId, int itemCount)
        {
            FeedId = feedId;
            Status = true;
            ItemCount = itemCount;
        }

        public int Id { get; set; }

        public int FeedId { get; set; }

        public Feed? Feed { get; set; }

        public DateTimeOffset SyncTime { get; set; } = DateTimeOffset.UtcNow;

        public bool Status { get; set; }

        public int? ItemCount { get; set; }

        public string? Error { get; set; }
    }
}
