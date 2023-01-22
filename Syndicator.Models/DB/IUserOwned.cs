namespace Syndicator.Models.DB
{
    public interface IUserOwned
    {
        public int UserId { get; set; }

        public User User { get; set; }
    }
}
