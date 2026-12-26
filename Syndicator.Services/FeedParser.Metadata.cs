using System.Globalization;
using System.ServiceModel.Syndication;
using System.Xml.Linq;
using Syndicator.Models.DTO;

namespace Syndicator.Services;

public sealed partial class FeedParser
{
    private const string Media = "http://search.yahoo.com/mrss/";

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string[] DistinctValues(IEnumerable<string?> values) => values.Select(Clean).OfType<string>()
        .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    private static bool IsDublinCore(string ns) => ns is "http://purl.org/dc/elements/1.1/" or "http://purl.org/dc/terms/";

    private static IEnumerable<string> DublinCore(SyndicationElementExtensionCollection extensions, string name)
    {
        foreach (var extension in extensions)
        {
            if (extension.OuterName != name || !IsDublinCore(extension.OuterNamespace)) continue;
            using var reader = extension.GetReader();
            if (Clean(((XElement)XNode.ReadFrom(reader)).Value) is { } value) yield return value;
        }
    }

    private static string[] Authors(IEnumerable<SyndicationPerson> people, SyndicationElementExtensionCollection extensions)
    {
        var authors = DistinctValues(people.Select(person => Clean(person.Name) ?? person.Email));
        // Keep the existing preference for explicit authors over Dublin Core fallbacks.
        return authors.Length > 0 ? authors : DistinctValues(DublinCore(extensions, "creator"));
    }

    private static string? Rights(TextSyndicationContent? copyright, SyndicationElementExtensionCollection extensions) =>
        Clean(copyright?.Text) ?? DublinCore(extensions, "rights").FirstOrDefault();

    private static bool InvalidLength(string? value) => value != null &&
        (!long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) || n < 0);

    private sealed record XmlDefaults(string[] Authors, string? Rights, Podcast Podcast);

    private static ArticleMetadata? ReadMetadata(SyndicationItem item, Uri? basis, XmlDefaults defaults, Podcast podcast)
    {
        var authors = Authors(item.Authors, item.ElementExtensions);
        if (authors.Length == 0) authors = podcast.Authors;
        if (authors.Length == 0 && item.SourceFeed is { } source)
            authors = Authors(source.Authors, source.ElementExtensions);
        if (authors.Length == 0) authors = defaults.Authors.Length > 0 ? defaults.Authors : defaults.Podcast.Authors;
        var categories = item.Categories.Select(c => Clean(c.Label) ?? c.Name)
            .Concat(DublinCore(item.ElementExtensions, "subject")).ToList();
        categories.AddRange(podcast.Categories.Length > 0 ? podcast.Categories : defaults.Podcast.Categories);
        var rights = Rights(item.Copyright, item.ElementExtensions);
        var files = new Dictionary<string, Attachment>(StringComparer.Ordinal);
        string? comments = null, thumbnail = null;

        foreach (var link in item.Links)
        {
            var url = WebUri(link.BaseUri ?? basis, link.Uri?.OriginalString)?.AbsoluteUri;
            if (url == null) continue;
            if (string.Equals(link.RelationshipType, "replies", StringComparison.OrdinalIgnoreCase))
            {
                if (comments == null || link.MediaType?.StartsWith("text/html", StringComparison.OrdinalIgnoreCase) == true)
                    comments = url;
            }
            else if (string.Equals(link.RelationshipType, "enclosure", StringComparison.OrdinalIgnoreCase))
                AddFile(files, url, Clean(link.Title), Clean(link.MediaType), link.Length, null);
        }

        foreach (var extension in item.ElementExtensions)
        {
            var isComments = extension.OuterName == "comments" && extension.OuterNamespace == "";
            if (!isComments && extension.OuterNamespace != Media) continue;
            using var reader = extension.GetReader();
            var root = (XElement)XNode.ReadFrom(reader);
            if (isComments)
            {
                comments ??= WebUri(ElementBase(root, basis), root.Value)?.AbsoluteUri;
                continue;
            }

            foreach (var element in root.DescendantsAndSelf().Where(e => e.Name.NamespaceName == Media))
            {
                switch (element.Name.LocalName)
                {
                    case "thumbnail":
                        thumbnail ??= WebUri(ElementBase(element, basis), (string?)element.Attribute("url"))?.AbsoluteUri;
                        break;
                    case "category":
                        categories.Add(element.Value);
                        break;
                    case "copyright":
                        rights ??= Clean(element.Value);
                        break;
                    case "content":
                        var url = WebUri(ElementBase(element, basis), (string?)element.Attribute("url"));
                        if (url == null) break;
                        var title = element.AncestorsAndSelf().Select(e => Clean(e.Element(e.Name.Namespace + "title")?.Value))
                            .FirstOrDefault(t => t != null);
                        long.TryParse((string?)element.Attribute("fileSize"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var size);
                        double.TryParse((string?)element.Attribute("duration"), NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds);
                        AddFile(files, url.AbsoluteUri, title, Clean((string?)element.Attribute("type")), size,
                            seconds > 0 && double.IsFinite(seconds) ? seconds : null);
                        break;
                }
            }
        }

        rights ??= defaults.Rights;
        thumbnail ??= podcast.Image ?? defaults.Podcast.Image;
        var explicitContent = podcast.Explicit ?? defaults.Podcast.Explicit;
        if (podcast.Duration is { } duration)
        {
            foreach (var file in files.Values)
                if (file.DurationSeconds == null && (file.MimeType == null ||
                    file.MimeType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase) ||
                    file.MimeType.StartsWith("video/", StringComparison.OrdinalIgnoreCase)))
                    AddFile(files, file.Url, null, null, 0, duration);
        }
        var tags = DistinctValues(categories);
        if (authors.Length == 0 && tags.Length == 0 && files.Count == 0 && thumbnail == null && rights == null && comments == null
            && podcast.Episode == null && podcast.Season == null && explicitContent == null && podcast.EpisodeType == null)
            return null;
        return new ArticleMetadata
        {
            Authors = authors, Categories = tags, Attachments = files.Values.ToArray(),
            Thumbnail = thumbnail, Rights = rights, Comments = comments,
            Episode = podcast.Episode, Season = podcast.Season, Explicit = explicitContent, EpisodeType = podcast.EpisodeType
        };
    }

    // LoadNormalized has already resolved nested xml:base declarations to absolute URLs.
    private static Uri? ElementBase(XElement element, Uri? basis) =>
        element.AncestorsAndSelf().Attributes(XNamespace.Xml + "base").FirstOrDefault() is { } declared
            ? new Uri(declared.Value) : basis;

    private static void AddFile(Dictionary<string, Attachment> files, string url, string? title, string? type,
        long size, double? duration)
    {
        // An enclosure and Media RSS often describe the same file with complementary fields.
        files.TryGetValue(url, out var existing);
        files[url] = new Attachment
        {
            Url = url, Title = existing?.Title ?? title, MimeType = existing?.MimeType ?? type,
            Size = existing?.Size ?? (size > 0 ? size : null), DurationSeconds = existing?.DurationSeconds ?? duration
        };
    }
}
