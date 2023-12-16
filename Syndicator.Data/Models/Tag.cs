using Syndicator.Data.Auth;

namespace Syndicator.Data.Models
{
    public class Tag : UserOwnedBase
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public string Color { get; set; } = "#000";

        public List<Feed> Feeds { get; } = new();
    }
}
