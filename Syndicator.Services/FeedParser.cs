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
        public (SyndicationFeed Source, Item[] Items) Parse(int feedId, byte[] body, CancellationToken token)
        {
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using var stream = new MemoryStream(body);
            // Cap structural work before the synchronous library materializes its object graph.
            var entries = 0;
            using (var check = XmlReader.Create(stream, settings))
                while (check.Read())
                {
                    token.ThrowIfCancellationRequested();
                    if (check.Depth > 128) throw new XmlException();
                    if (check.NodeType == XmlNodeType.Element && check.LocalName is "item" or "entry" && ++entries > 10000)
                        throw new XmlException();
                }
            stream.Position = 0;
            using var reader = XmlReader.Create(stream, settings);
            token.ThrowIfCancellationRequested();
            var source = SyndicationFeed.Load(reader);
            token.ThrowIfCancellationRequested();
            var items = new Dictionary<string, Item>(StringComparer.Ordinal);
            foreach (var entry in source.Items)
            {
                token.ThrowIfCancellationRequested();
                var item = MapItem(feedId, entry);
                items.TryAdd(item.UniqueId, item);
            }
            token.ThrowIfCancellationRequested();
            return (source, items.Values.ToArray());
        }

        private Item MapItem(int feedId, SyndicationItem i)
        {
            var published = i.PublishDate == default ? i.LastUpdatedTime : i.PublishDate;
            return new Item
            {
                FeedId = feedId,
                Unread = true,
                Title = i.Title?.Text ?? "(untitled)",
                Author = GetAuthor(i.Authors),
                Content = ReadContent(i),
                Datetime = published == default ? DateTime.UnixEpoch : published.UtcDateTime,
                UpdateTime = i.LastUpdatedTime.UtcDateTime,
                Link = GetLink(i.Links),
                UniqueId = GetId(i)
            };
        }

        private static string GetId(SyndicationItem item)
        {
            if (!string.IsNullOrWhiteSpace(item.Id)) return item.Id;

            var title = item.Title?.Text.ToLowerInvariant() ?? "";
            var url = GetLink(item.Links) ?? "";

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

        private static string? GetLink(IEnumerable<SyndicationLink> links) => links.FirstOrDefault()?.Uri?.ToString();

        private static string? GetAuthor(IEnumerable<SyndicationPerson> authors)
        {
            var author = authors.FirstOrDefault();
            if (author is null) return null;

            if (!string.IsNullOrWhiteSpace(author.Name)) return author.Name;
            if (!string.IsNullOrWhiteSpace(author.Email)) return author.Email;

            return null;
        }

        private string? ReadContent(SyndicationItem item)
        {
            // RSS content:encoded is exposed as an extension rather than SyndicationItem.Content.
            foreach (var extension in item.ElementExtensions)
            {
                if (extension.OuterName != "encoded" || extension.OuterNamespace != "http://purl.org/rss/1.0/modules/content/")
                    continue;

                using var reader = extension.GetReader();
                var html = sanitizer.Sanitize(((XElement)XNode.ReadFrom(reader)).Value);
                if (!string.IsNullOrWhiteSpace(html)) return html;
            }

            return (item.Content ?? item.Summary) switch
            {
                null => null,
                TextSyndicationContent textContent => sanitizer.Sanitize(textContent.Text),
                UrlSyndicationContent urlContent => urlContent.Url.ToString(),
                XmlSyndicationContent => "Unhandled XmlContent",
                _ => null
            };
        }

    }
}
