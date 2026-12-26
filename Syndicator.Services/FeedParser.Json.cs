using System.Net;
using System.ServiceModel.Syndication;
using System.Text.Json;
using Syndicator.Models.DTO;
using Item = Syndicator.Data.Models.Item;

namespace Syndicator.Services;

public sealed partial class FeedParser
{
    private static class JsonFields
    {
        public static string? Text(JsonElement obj, string name) =>
            obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(name, out var field)
                && field.ValueKind == JsonValueKind.String && field.GetString() is { } value
                && !string.IsNullOrWhiteSpace(value) ? value : null;

        public static IEnumerable<JsonElement> Array(JsonElement obj, string name) =>
            obj.TryGetProperty(name, out var field) && field.ValueKind == JsonValueKind.Array
                ? field.EnumerateArray() : [];

        public static string[] Authors(JsonElement obj)
        {
            var names = DistinctValues(Array(obj, "authors").Select(a => Text(a, "name") ?? Text(a, "url")));
            if (names.Length == 0 && obj.TryGetProperty("author", out var author)
                && (Text(author, "name") ?? Text(author, "url")) is { } name) return [name];
            return names;
        }

        public static DateTime? Date(JsonElement obj, string name) =>
            obj.TryGetProperty(name, out var field) && field.ValueKind == JsonValueKind.String
                && field.TryGetDateTimeOffset(out var value) ? value.UtcDateTime : null;

        public static IEnumerable<Attachment> Attachments(JsonElement obj, Uri? basis)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var file in Array(obj, "attachments"))
            {
                var url = WebUri(basis, Text(file, "url"))?.AbsoluteUri;
                if (url == null || !seen.Add(url)) continue;
                yield return new Attachment
                {
                    Url = url, Title = Text(file, "title"), MimeType = Text(file, "mime_type"),
                    Size = file.TryGetProperty("size_in_bytes", out var size) && size.ValueKind == JsonValueKind.Number
                        && size.TryGetInt64(out var bytes) && bytes >= 0 ? bytes : null,
                    DurationSeconds = file.TryGetProperty("duration_in_seconds", out var time) && time.ValueKind == JsonValueKind.Number
                        && time.TryGetDouble(out var seconds) && double.IsFinite(seconds) && seconds >= 0 ? seconds : null
                };
            }
        }
    }

    private (SyndicationFeed Source, Item[] Items) ParseJson(int feedId, ReadOnlyMemory<byte> body,
        CancellationToken token, Uri? feedUri)
    {
        using var document = JsonDocument.Parse(body, new JsonDocumentOptions { MaxDepth = 128 });
        var root = document.RootElement;
        if (JsonFields.Text(root, "version") is not ("https://jsonfeed.org/version/1" or "https://jsonfeed.org/version/1.1")
            || !root.TryGetProperty("items", out var entries) || entries.ValueKind != JsonValueKind.Array
            || entries.GetArrayLength() > 10000) throw new FormatException();
        var source = new SyndicationFeed
        {
            Title = new TextSyndicationContent(JsonFields.Text(root, "title") ?? ""),
            ImageUrl = WebUri(feedUri, JsonFields.Text(root, "favicon")) ?? WebUri(feedUri, JsonFields.Text(root, "icon"))
        };
        if (WebUri(feedUri, JsonFields.Text(root, "home_page_url")) is { } home)
            source.Links.Add(SyndicationLink.CreateAlternateLink(home));
        var authors = JsonFields.Authors(root);
        var items = new Dictionary<string, Item>(StringComparer.Ordinal);
        foreach (var entry in entries.EnumerateArray())
        {
            token.ThrowIfCancellationRequested();
            var id = JsonFields.Text(entry, "id") ?? throw new FormatException();
            if (items.ContainsKey(id)) continue;
            var link = WebUri(feedUri, JsonFields.Text(entry, "url")) ?? WebUri(feedUri, JsonFields.Text(entry, "external_url"));
            var byline = JsonFields.Authors(entry);
            if (byline.Length == 0) byline = authors;
            var modified = JsonFields.Date(entry, "date_modified");
            var text = JsonFields.Text(entry, "content_text") ?? JsonFields.Text(entry, "summary");
            var content = Sanitize(JsonFields.Text(entry, "content_html"), link ?? feedUri)
                ?? WebUtility.HtmlEncode(text)?.ReplaceLineEndings("<br>");
            items.Add(id, new Item
            {
                FeedId = feedId, UniqueId = id, Unread = true, Link = link?.AbsoluteUri,
                Title = JsonFields.Text(entry, "title") ?? "(untitled)", Content = content,
                Author = byline.Length > 0 ? string.Join(", ", byline) : null,
                Datetime = JsonFields.Date(entry, "date_published") ?? modified ?? DateTime.UnixEpoch,
                UpdateTime = modified ?? default,
                Metadata = new ArticleMetadata
                {
                    Authors = byline,
                    Categories = DistinctValues(JsonFields.Array(entry, "tags")
                        .Where(t => t.ValueKind == JsonValueKind.String).Select(t => t.GetString())),
                    Thumbnail = (WebUri(feedUri, JsonFields.Text(entry, "image")) ?? WebUri(feedUri, JsonFields.Text(entry, "banner_image")))?.AbsoluteUri,
                    Attachments = JsonFields.Attachments(entry, feedUri).ToArray()
                }
            });
        }
        return (source, items.Values.ToArray());
    }
}
