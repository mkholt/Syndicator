namespace Syndicator.Models.DTO
{
    public class BaseTag
    {
        public int Id { get; set; }

        public string Name { get; set; }

        public string Color { get; set; }
    }

    public class Tag : BaseTag
    {
        public List<TagFeed> Feeds { get; set; } = new();
    }

    public class TagFeed : BaseFeed
    {
        public List<Item> Items { get; set; } = new();
    }
}