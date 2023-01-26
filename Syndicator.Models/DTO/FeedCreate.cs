namespace Syndicator.Models.DTO
{
    public class FeedCreate
    {
        public string? Name { get; set; }

        public string? Url { get; set; }

        public List<string> Tags { get; set; } = new();
    }
}
