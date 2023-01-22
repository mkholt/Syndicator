namespace Syndicator.Models.DTO
{
    public class SyncStatus
    {
        public int FeedId { get; set; }

        public string Feed { get; set; }

        public bool Status { get; set; }

        public int? ItemCount { get; set; }

        public string? Error { get; set; }

        public SyncStatus(int feedId, string? feed, int itemCount)
        {
            FeedId = feedId;
            Feed = feed ?? "";
            Status = true;
            ItemCount = itemCount;
        }

        public SyncStatus(int feedId, string? feed, string? error)
        {
            FeedId = feedId;
            Feed = feed ?? "";
            Status = false;
            Error = error;
        }
    }
}
