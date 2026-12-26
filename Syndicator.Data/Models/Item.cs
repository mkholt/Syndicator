using Syndicator.Data.Auth;

namespace Syndicator.Data.Models
{
    public class Item : UserOwnedBase
    {
        public int ItemId { get; set; }

        public int FeedId { get; set; }

        public string UniqueId { get; set; } = string.Empty;

        public DateTime Datetime { get; set; }

        public DateTime UpdateTime { get; set; }

        public string Title { get; set; } = string.Empty;

        public string? Content { get; set; }

        public string? Link { get; set; }

        public string? Author { get; set; }

        public Syndicator.Models.DTO.ArticleMetadata? Metadata { get; set; }

        public bool Unread { get; set; }

        public bool Starred { get; set; }
    }
}
