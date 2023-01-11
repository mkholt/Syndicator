namespace syndicator_backend.Models
{
    public interface IUserOwned
    {
        public int UserId { get; set; }

        public User User { get; set; }
    }
}
