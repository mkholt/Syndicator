using System.Xml;
using System.Xml.Linq;

namespace Syndicator.Services;

public sealed partial class FeedParser
{
    private static readonly XNamespace Rdf = "http://www.w3.org/1999/02/22-rdf-syntax-ns#";
    private static readonly XNamespace Rss1 = "http://purl.org/rss/1.0/";

    private static bool IsLegacyVersion(string? version) => version is "0.91" or "0.92" or "0.93" or "0.94";

    private static bool IsLegacyFeed(XmlReader reader) =>
        (reader.LocalName == "RDF" && reader.NamespaceURI == Rdf.NamespaceName) ||
        (reader.Name == "rss" && IsLegacyVersion(reader.GetAttribute("version")));

    // Translate only the RSS vocabulary; leave extensions for the same mapper as RSS 2.0.
    private static string? NormalizeLegacyFeed(XDocument document, Uri? feedUri)
    {
        var root = document.Root!;
        if (root.Name == "rss" && IsLegacyVersion((string?)root.Attribute("version")))
            root.SetAttributeValue("version", "2.0");
        if (root.Name != Rdf + "RDF") return null;
        var channel = root.Element(Rss1 + "channel") ?? throw new XmlException("Missing RSS 1.0 channel");
        var channelId = RdfId(channel, feedUri);
        var sequence = channel.Element(Rss1 + "items")?.Element(Rdf + "Seq");
        var order = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var li in sequence?.Elements(Rdf + "li") ?? [])
            if (Resource(li, "resource", feedUri) is { } key) order.TryAdd(key, order.Count);

        channel.Element(Rss1 + "items")?.Remove();
        channel.Element(Rss1 + "image")?.Remove();
        if (root.Element(Rss1 + "image") is { } image)
        {
            image.Remove();
            ConvertRssElement(image, "image");
            channel.Add(image);
        }
        ConvertRssElement(channel, "channel");

        // Missing references are harmless. Keep unlisted items in document order after the sequence.
        var items = root.Elements(Rss1 + "item").Select(item =>
        {
            var id = RdfId(item, feedUri);
            var link = item.Element(Rss1 + "link");
            var url = link == null ? null : WebUri(ElementBase(link, feedUri), link.Value)?.AbsoluteUri;
            return (Item: item, Id: id ?? url, Url: url);
        }).OrderBy(entry => order.GetValueOrDefault(entry.Id ?? "", int.MaxValue)).ToArray();
        // Detach in one pass rather than unlinking siblings in arbitrary sequence order.
        root.RemoveNodes();
        foreach (var (item, id, url) in items)
        {
            // RDF items were siblings, not children inheriting the channel's own base.
            if (channel.Attribute(XNamespace.Xml + "base") != null && item.Attribute(XNamespace.Xml + "base") == null)
                item.SetAttributeValue(XNamespace.Xml + "base", ElementBase(root, feedUri)?.AbsoluteUri);
            ConvertRssElement(item, "item");
            if (id != null)
            {
                item.Add(new XElement("guid", new XAttribute("isPermaLink", "false"), id));
                if (url == null && WebUri(null, id) is { } permalink)
                    item.SetElementValue("link", permalink.AbsoluteUri);
            }
            channel.Add(item);
        }
        root.ReplaceWith(new XElement("rss", new XAttribute("version", "2.0"),
            root.Attribute(XNamespace.Xml + "base"), channel));
        return channelId;
    }

    private static string? RdfId(XElement node, Uri? feedUri) =>
        Resource(node, "about", feedUri) ?? DcValue(node, "identifier");

    private static string? Resource(XElement node, string attribute, Uri? feedUri)
    {
        var value = Clean((string?)node.Attribute(Rdf + attribute));
        if (value == null && attribute == "about" && Clean((string?)node.Attribute(Rdf + "ID")) is { } id)
            value = "#" + id;
        if (value == null) return null;
        return Uri.TryCreate(ElementBase(node, feedUri), value, out var uri) ? uri.AbsoluteUri : value;
    }

    private static string? DcValue(XElement parent, string name) => parent.Elements()
        .Where(e => e.Name.LocalName == name && IsDublinCore(e.Name.NamespaceName))
        .Select(e => Clean(e.Value)).FirstOrDefault(value => value != null);

    private static void ConvertRssElement(XElement node, string name)
    {
        node.Name = name;
        foreach (var child in node.Elements().Where(e => e.Name.Namespace == Rss1))
            child.Name = child.Name.LocalName;
        foreach (var field in new[] { "title", "description" })
            if (node.Element(field) == null && DcValue(node, field) is { } value)
                node.Add(new XElement(field, value));
    }
}
