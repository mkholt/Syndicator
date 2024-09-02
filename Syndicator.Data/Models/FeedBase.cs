using Syndicator.Data.Auth;

namespace Syndicator.Data.Models
{
    public class FeedBase : UserOwnedBase
    {
        public int FeedId { get; set; }

        public string Name { get; set; } = string.Empty;

        public string URL { get; set; } = string.Empty;

        public string? Icon { get; set; }
    }
}
