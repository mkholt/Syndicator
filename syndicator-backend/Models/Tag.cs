namespace syndicator_backend.Models
{
    public class Tag : IUserOwned
    {
        public int Id { get; set; }

        public string Name { get; set; }

        public string Color { get; set; } = "#000";

        public int UserId { get; set; }

        public User User { get; set; }

        public List<Feed> Feeds { get; } = new();
    }
}
