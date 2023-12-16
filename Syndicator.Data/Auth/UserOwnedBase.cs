using System.ComponentModel.DataAnnotations;

namespace Syndicator.Data.Auth
{
    public class UserOwnedBase : IUserOwned
    {
        [Required]
        [MaxLength(40)]
        public string OwnedBy { get; private set; } = string.Empty;

        public void SetOwnedBy(string protectKey)
        {
            OwnedBy = protectKey;
        }
    }
}
