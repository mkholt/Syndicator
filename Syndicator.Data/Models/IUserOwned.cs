namespace Syndicator.Data.Models
{
    public interface IUserOwned
    {
        public int UserId { get; set; }

        public User User { get; set; }
    }
}
