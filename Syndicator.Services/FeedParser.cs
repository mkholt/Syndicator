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
    public sealed partial class FeedParser
    {
        private readonly HtmlSanitizer sanitizer;

        public FeedParser(HtmlSanitizer sanitizer)
        {
            this.sanitizer = sanitizer;
            // Keep in sync with the reader's independent allowlist for stored articles.
            sanitizer.AllowedTags.IntersectWith(("a abbr article aside b blockquote br caption cite code dd del div dl dt em " +
                "figcaption figure h1 h2 h3 h4 h5 h6 hr i img ins kbd li main mark ol p pre q s samp section small span " +
                "strong sub sup table tbody td tfoot th thead time tr u ul var wbr").Split(' '));
            sanitizer.AllowedAttributes.IntersectWith(["href", "src", "alt", "title", "lang", "dir"]);
            sanitizer.AllowedSchemes.IntersectWith(["http", "https"]);
        }

        public (SyndicationFeed Source, Item[] Items) Parse(int feedId, byte[] body, CancellationToken token, Uri? feedUri = null)
        {
            token.ThrowIfCancellationRequested();
            // Detect by content: some publishers serve JSON Feed as text/plain.
            var start = body.AsSpan().StartsWith(Encoding.UTF8.Preamble) ? Encoding.UTF8.Preamble.Length : 0;
            while (start < body.Length && body[start] is 9 or 10 or 13 or 32) start++;
            if (start < body.Length && body[start] == '{')
            {
                try { return ParseJson(feedId, body.AsMemory(start), token, feedUri); }
                catch (System.Text.Json.JsonException ex) { throw new FormatException("Malformed JSON feed", ex); }
            }

            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using var stream = new MemoryStream(body);
            // Cap structural work before the synchronous library materializes its object graph.
            var entries = 0;
            var normalize = false;
            using (var check = XmlReader.Create(stream, settings))
                while (check.Read())
                {
                    token.ThrowIfCancellationRequested();
                    if (check.NodeType == XmlNodeType.Element)
                        normalize |= (check.Depth == 0 && IsLegacyFeed(check))
                            || check.GetAttribute("base", XNamespace.Xml.NamespaceName) != null
                            || (check.LocalName is "link" or "enclosure" && InvalidLength(check.GetAttribute("length")));
                    if (check.Depth > 128) throw new XmlException();
                    if (check.NodeType == XmlNodeType.Element && check.LocalName is "item" or "entry" && ++entries > 10000)
                        throw new XmlException();
                }
            stream.Position = 0;
            settings.IgnoreWhitespace = normalize;
            using var reader = XmlReader.Create(stream, settings);
            token.ThrowIfCancellationRequested();
            reader.MoveToContent();
            var atom = reader.LocalName == "feed";
            var source = normalize ? LoadNormalized(reader, feedUri) : SyndicationFeed.Load(reader);
            var defaults = new XmlDefaults(Authors(source.Authors, source.ElementExtensions),
                Rights(source.Copyright, source.ElementExtensions),
                ReadPodcast(source.ElementExtensions, source.BaseUri ?? feedUri));
            token.ThrowIfCancellationRequested();
            var items = new Dictionary<string, Item>(StringComparer.Ordinal);
            foreach (var entry in source.Items)
            {
                token.ThrowIfCancellationRequested();
                var item = MapItem(feedId, entry, defaults, feedUri, atom);
                items.TryAdd(item.UniqueId, item);
            }
            token.ThrowIfCancellationRequested();
            return (source, items.Values.ToArray());
        }

        // The syndication formatter cannot combine two relative xml:base values. Resolve
        // declarations before loading, but never synthesize a feed base for icon discovery.
        private static SyndicationFeed LoadNormalized(XmlReader reader, Uri? feedUri)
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
            var channelId = NormalizeLegacyFeed(document, feedUri);
            // Invalid optional lengths otherwise cause the formatter to reject the whole feed.
            foreach (var element in document.Descendants().Where(e => e.Name.LocalName is "link" or "enclosure"))
                if (InvalidLength((string?)element.Attribute("length"))) element.Attribute("length")!.Remove();
            using var normalized = document.CreateReader();
            var source = SyndicationFeed.Load(normalized);
            source.Id ??= channelId;
            return source;
        }

        private Item MapItem(int feedId, SyndicationItem i, XmlDefaults defaults, Uri? feedUri, bool atom)
        {
            // Invalid dates can surface lazily, including during fallback ID serialization.
            DateTimeOffset published, updated;
            try { published = i.PublishDate; }
            catch (XmlException) { published = i.PublishDate = default; }
            try { updated = i.LastUpdatedTime; }
            catch (XmlException) { updated = i.LastUpdatedTime = default; }
            if (published == default)
                DateTimeOffset.TryParse(DublinCore(i.ElementExtensions, "date").FirstOrDefault(), CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal, out published);
            if (published == default) published = updated == default ? DateTimeOffset.UnixEpoch : updated;

            var basis = i.BaseUri ?? feedUri;
            var link = GetLink(i.Links, basis);
            var podcast = ReadPodcast(i.ElementExtensions, basis);
            var metadata = ReadMetadata(i, basis, defaults, podcast);
            return new Item
            {
                FeedId = feedId,
                Unread = true,
                Title = string.IsNullOrWhiteSpace(i.Title?.Text) ? "(untitled)" : i.Title.Text,
                Author = metadata?.Authors.Length > 0 ? string.Join(", ", metadata.Authors) : null,
                Metadata = metadata,
                Content = ReadContent(i, basis ?? link, atom) ?? Sanitize(podcast.Summary, podcast.SummaryBase ?? basis ?? link),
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
                && uri.Scheme is "http" or "https" && uri.UserInfo.Length == 0 ? uri : null;

        internal static string? RootLink(SyndicationFeed source, Uri feedUri) =>
            GetLink(source.Links, source.BaseUri ?? feedUri)?.AbsoluteUri;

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
