namespace Syndicator.Models.DTO
{
    public class SyncStatus(int feedId, string? feedName)
    {
        public int FeedId { get; set; } = feedId;

        public string Feed { get; set; } = feedName ?? string.Empty;

        public bool Status { get; set; }

        public bool AlreadyRunning { get; set; }

        public int? ItemCount { get; set; }

        public string? Error { get; set; }

        public DateTimeOffset SyncTime { get; set; } = DateTimeOffset.UtcNow;

        public static SyncStatus Success(int feedId, string? feedName, int itemCount) => new(feedId, feedName)
        {
            Status = true,
            ItemCount = itemCount
        };

        public static SyncStatus Failure(int feedId, string? feedName, string? error) => new(feedId, feedName)
        {
            Status = false,
            Error = error
        };
    }
}
