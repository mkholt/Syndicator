namespace Syndicator.Models.DTO
{
    public class Feed
    {
        public int Id { get; set; }

        public string? Name { get; set; }

        public string? Url { get; set; }

        public string? Icon { get; set; }

        public int ItemCount { get; set; }

        public int UnreadCount { get; set; }

        public List<Item> Items { get; set; } = new();

        public List<string> Tags { get; set; } = new();
    }
}
