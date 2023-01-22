namespace Syndicator.Models.DB
{
    public class Item : IUserOwned
    {
        public int ItemId { get; set; }

        public string UniqueId { get; set; }

        public DateTime Datetime { get; set; }

        public DateTime UpdateTime { get; set; }

        public string Title { get; set; }

        public string Content { get; set; }

        public string Thumbnail { get; set; }

        public string Icon { get; set; }

        public bool Unread { get; set; }

        public bool Starred { get; set; }

        public string Link { get; set; }

        public string Author { get; set; }

        public int FeedId { get; set; }

        public Feed Feed { get; set; }

        public int UserId { get; set; }

        public User User { get; set; }
    }
}
