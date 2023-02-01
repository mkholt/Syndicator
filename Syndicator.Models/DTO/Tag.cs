namespace Syndicator.Models.DTO
{
    public class Tag
    {
        public int Id { get; set; }

        public string? Name { get; set; }

        public string? Color { get; set; }

        public List<TagFeed> Feeds { get; set; } = new();
    }
}