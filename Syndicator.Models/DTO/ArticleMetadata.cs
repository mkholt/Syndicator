namespace Syndicator.Models.DTO;

public sealed class ArticleMetadata
{
    public string[] Authors { get; init; } = [];
    public string[] Categories { get; init; } = [];
    public Attachment[] Attachments { get; init; } = [];
    public string? Thumbnail { get; init; }
    public string? Rights { get; init; }
    public string? Comments { get; init; }
}

public sealed class Attachment
{
    public required string Url { get; init; }
    public string? Title { get; init; }
    public string? MimeType { get; init; }
    public long? Size { get; init; }
    public double? DurationSeconds { get; init; }
}
