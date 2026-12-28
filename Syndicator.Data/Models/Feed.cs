using Syndicator.Data.Auth;

namespace Syndicator.Data.Models
{
    public class Feed : FeedBase
    {       
        public string? WebhookKeyHash { get; set; }
        public bool AwaitingTitle { get; set; }
        public string? RootLink { get; set; }
        public string? ValidatorTarget { get; set; }
        public string? ETag { get; set; }
        public DateTimeOffset? LastModified { get; set; }
        public DateTime? LastSuccessUtc { get; set; }
        public DateTime? LastNewItemUtc { get; set; }
        public DateTime? NextCheckUtc { get; set; }
        public DateTime? RetryAfterUtc { get; set; }
        public int Failures { get; set; }
        public int Unchanged { get; set; }
        public bool Disabled { get; set; }
        public Guid? ClaimId { get; set; }
        public DateTime? LeaseUntilUtc { get; set; }

        public List<SyncStatus> Status { get; set; } = [];

        public List<Item> Items { get; } = [];

        public List<Tag> Tags { get; } = [];
    }
}
