namespace syndicator_backend.DTO
{
    public class Tag
    {
        public int Id { get; set; }

        public string? Name { get; set; }

        public string? Color { get; set; }

        public List<Feed> Feeds { get; set; } = new();
    }
}
