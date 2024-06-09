using Syndicator.Data.Auth;
using System.ComponentModel.DataAnnotations;

namespace Syndicator.Data.Models
{
    public class Tag : UserOwnedBase
    {
        public const string DefaultColor = "#000";

        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;

        [MaxLength(9)]
        public string Color { get; set; } = DefaultColor;

        public List<Feed> Feeds { get; } = [];
    }
}
