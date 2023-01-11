namespace syndicator_backend.DTO
{
    public class Item
    {
        public int ItemId { get; set; }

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
    }

    public enum ItemFilter
    {
        Unread,
        Starred
    }
}
