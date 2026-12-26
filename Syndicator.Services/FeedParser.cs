using System.Globalization;
using System.Net;
using System.ServiceModel.Syndication;
using System.Xml;
using System.Xml.Linq;
using System.Text;
using System.Security.Cryptography;
using Ganss.Xss;
using Syndicator.Data.Models;

namespace Syndicator.Services
{
    public sealed class FeedParser(HtmlSanitizer sanitizer)
    {
        public (SyndicationFeed Source, Item[] Items) Parse(int feedId, byte[] body, CancellationToken token, Uri? feedUri = null)
        {
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using var stream = new MemoryStream(body);
            // Cap structural work before the synchronous library materializes its object graph.
            var entries = 0;
            var hasBase = false;
            using (var check = XmlReader.Create(stream, settings))
                while (check.Read())
                {
                    token.ThrowIfCancellationRequested();
                    hasBase |= check.NodeType == XmlNodeType.Element && check.GetAttribute("base", XNamespace.Xml.NamespaceName) != null;
                    if (check.Depth > 128) throw new XmlException();
                    if (check.NodeType == XmlNodeType.Element && check.LocalName is "item" or "entry" && ++entries > 10000)
                        throw new XmlException();
                }
            stream.Position = 0;
            settings.IgnoreWhitespace = hasBase;
            using var reader = XmlReader.Create(stream, settings);
            token.ThrowIfCancellationRequested();
            reader.MoveToContent();
            var atom = reader.LocalName == "feed";
            var source = hasBase ? LoadWithBases(reader, feedUri) : SyndicationFeed.Load(reader);
            var feedAuthor = GetAuthor(source.Authors) ?? Creator(source.ElementExtensions);
            token.ThrowIfCancellationRequested();
            var items = new Dictionary<string, Item>(StringComparer.Ordinal);
            foreach (var entry in source.Items)
            {
                token.ThrowIfCancellationRequested();
                var item = MapItem(feedId, entry, feedAuthor, feedUri, atom);
                items.TryAdd(item.UniqueId, item);
            }
            token.ThrowIfCancellationRequested();
            return (source, items.Values.ToArray());
        }

        // The syndication formatter cannot combine two relative xml:base values. Resolve
        // declarations before loading, but never synthesize a feed base for icon discovery.
        private static SyndicationFeed LoadWithBases(XmlReader reader, Uri? feedUri)
        {
            var document = XDocument.Load(reader);
            var name = XNamespace.Xml + "base";
            foreach (var attribute in document.Descendants().Attributes(name).ToArray())
            {
                var parent = attribute.Parent!.Ancestors().Attributes(name).FirstOrDefault();
                var basis = parent == null ? feedUri : new Uri(parent.Value);
                if (Uri.TryCreate(basis, attribute.Value, out var resolved))
                    attribute.Value = resolved.AbsoluteUri;
                else
                    attribute.Remove();
            }
            using var normalized = document.CreateReader();
            return SyndicationFeed.Load(normalized);
        }

        private Item MapItem(int feedId, SyndicationItem i, string? feedAuthor, Uri? feedUri, bool atom)
        {
            // Invalid dates can surface lazily, including during fallback ID serialization.
            DateTimeOffset published, updated;
            try { published = i.PublishDate; }
            catch (XmlException) { published = i.PublishDate = default; }
            try { updated = i.LastUpdatedTime; }
            catch (XmlException) { updated = i.LastUpdatedTime = default; }
            if (published == default)
                DateTimeOffset.TryParse(DublinCore(i.ElementExtensions, "date"), CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal, out published);
            if (published == default) published = updated == default ? DateTimeOffset.UnixEpoch : updated;

            var basis = i.BaseUri ?? feedUri;
            var link = GetLink(i.Links, basis);
            return new Item
            {
                FeedId = feedId,
                Unread = true,
                Title = string.IsNullOrWhiteSpace(i.Title?.Text) ? "(untitled)" : i.Title.Text,
                Author = GetAuthor(i.Authors) ?? Creator(i.ElementExtensions)
                    ?? GetAuthor(i.SourceFeed?.Authors) ?? feedAuthor,
                Content = ReadContent(i, basis ?? link, atom),
                Datetime = published.UtcDateTime,
                UpdateTime = updated.UtcDateTime,
                Link = link?.AbsoluteUri,
                UniqueId = GetId(i, link?.AbsoluteUri)
            };
        }

        private static string GetId(SyndicationItem item, string? url)
        {
            if (!string.IsNullOrWhiteSpace(item.Id)) return item.Id;

            var title = item.Title?.Text.ToLowerInvariant() ?? "";
            string key;
            if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(url))
            {
                var sb = new StringBuilder();
                using (var writer = XmlWriter.Create(sb)) item.SaveAsRss20(writer);

                key = sb.ToString();
            }
            else
            {
                key = $"{title}-{url}";
            }

            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
            return Convert.ToHexStringLower(hash);
        }

        private static Uri? WebUri(Uri? basis, string? value) =>
            !string.IsNullOrWhiteSpace(value) && Uri.TryCreate(basis, value.Trim(), out var uri)
                && uri.Scheme is "http" or "https" ? uri : null;

        private static Uri? GetLink(IEnumerable<SyndicationLink> links, Uri? basis)
        {
            Uri? fallback = null;
            foreach (var link in links)
            {
                // An omitted Atom rel means alternate. Never open a self link or enclosure.
                if (!string.IsNullOrWhiteSpace(link.RelationshipType)
                    && !string.Equals(link.RelationshipType, "alternate", StringComparison.OrdinalIgnoreCase)) continue;
                var uri = WebUri(link.BaseUri ?? basis, link.Uri?.OriginalString);
                if (uri == null) continue;
                var type = link.MediaType?.Split(';')[0].Trim().ToLowerInvariant();
                if (type is "text/html" or "application/xhtml+xml") return uri;
                fallback ??= uri;
            }
            return fallback;
        }

        private static string? GetAuthor(IEnumerable<SyndicationPerson>? authors) => authors?
            .Select(a => string.IsNullOrWhiteSpace(a.Name) ? a.Email : a.Name)
            .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim();

        private static string? Creator(SyndicationElementExtensionCollection extensions) => DublinCore(extensions, "creator");

        private static string? DublinCore(SyndicationElementExtensionCollection extensions, string name)
        {
            foreach (var extension in extensions)
            {
                if (extension.OuterName != name || extension.OuterNamespace is not
                    ("http://purl.org/dc/elements/1.1/" or "http://purl.org/dc/terms/")) continue;
                using var reader = extension.GetReader();
                var value = ((XElement)XNode.ReadFrom(reader)).Value.Trim();
                if (value.Length > 0) return value;
            }
            return null;
        }

        private string? ReadContent(SyndicationItem item, Uri? basis, bool atom)
        {
            // RSS content:encoded is exposed as an extension rather than SyndicationItem.Content.
            foreach (var extension in item.ElementExtensions)
            {
                if (extension.OuterName != "encoded" || extension.OuterNamespace != "http://purl.org/rss/1.0/modules/content/")
                    continue;

                using var reader = extension.GetReader();
                var element = (XElement)XNode.ReadFrom(reader);
                var html = Sanitize(InnerMarkup(element), WebUri(basis, (string?)element.Attribute(XNamespace.Xml + "base")) ?? basis);
                if (html != null) return html;
            }

            return ReadInline(item.Content, basis, atom) ?? ReadInline(item.Summary, basis, atom);
        }

        private string? ReadInline(SyndicationContent? content, Uri? basis, bool atom)
        {
            // External content is not article text. Use the summary without fetching src.
            if (content == null || content is UrlSyndicationContent) return null;
            if (content.AttributeExtensions.TryGetValue(new XmlQualifiedName("base", XNamespace.Xml.NamespaceName), out var declared))
                basis = WebUri(basis, declared) ?? basis;

            if (content is TextSyndicationContent text)
                return Sanitize(atom && text.Type == "text" ? WebUtility.HtmlEncode(text.Text) : text.Text, basis);
            if (content is XmlSyndicationContent xml)
            {
                using var reader = xml.GetReaderAtContent();
                return Sanitize(InnerMarkup(XElement.Load(reader)), basis);
            }
            return null;
        }

        private static string InnerMarkup(XElement element) => element.HasElements
            ? string.Concat(element.Nodes().Select(node => node.ToString(SaveOptions.DisableFormatting)))
            : element.Value;

        private string? Sanitize(string? markup, Uri? basis)
        {
            if (string.IsNullOrWhiteSpace(markup)) return null;
            var html = sanitizer.Sanitize(markup, basis?.AbsoluteUri ?? "");
            return string.IsNullOrWhiteSpace(html) ? null : html;
        }
    }
}
