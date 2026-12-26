using System.Globalization;
using System.ServiceModel.Syndication;
using System.Xml.Linq;

namespace Syndicator.Services;

public sealed partial class FeedParser
{
    private sealed class Podcast
    {
        public string[] Authors { get; init; } = [];
        public string[] Categories { get; init; } = [];
        public string? Image { get; init; }
        public string? Summary { get; init; }
        public Uri? SummaryBase { get; init; }
        public double? Duration { get; init; }
        public int? Episode { get; init; }
        public int? Season { get; init; }
        public bool? Explicit { get; init; }
        public string? EpisodeType { get; init; }
    }

    private static readonly Podcast NoPodcast = new();

    private static Podcast ReadPodcast(SyndicationElementExtensionCollection extensions, Uri? basis)
    {
        List<XElement>? fields = null;
        foreach (var extension in extensions)
        {
            if (extension.OuterNamespace is not ("http://www.itunes.com/dtds/podcast-1.0.dtd" or
                "https://www.itunes.com/dtds/podcast-1.0.dtd")) continue;
            using var reader = extension.GetReader();
            (fields ??= []).Add((XElement)XNode.ReadFrom(reader));
        }
        if (fields == null) return NoPodcast;

        IEnumerable<XElement> All(string name) => fields.Where(e => e.Name.LocalName == name);
        string? Text(string name) => Clean(All(name).FirstOrDefault()?.Value);
        int? Number(string name) => int.TryParse(Text(name), NumberStyles.None, CultureInfo.InvariantCulture, out var n)
            && n > 0 ? n : null;
        var summary = All("summary").FirstOrDefault();
        var type = Text("episodeType")?.ToLowerInvariant();
        return new Podcast
        {
            Authors = DistinctValues(All("author").Select(e => e.Value)),
            Categories = DistinctValues(All("category").SelectMany(e => e.DescendantsAndSelf(e.Name))
                .Select(e => (string?)e.Attribute("text") ?? (e.HasElements ? null : e.Value))),
            Image = All("image").Select(e => WebUri(ElementBase(e, basis), (string?)e.Attribute("href"))?.AbsoluteUri)
                .FirstOrDefault(url => url != null),
            Summary = summary == null ? null : InnerMarkup(summary),
            SummaryBase = summary == null ? null : ElementBase(summary, basis),
            Duration = PodcastDuration(Text("duration")),
            Episode = Number("episode"), Season = Number("season"),
            Explicit = Text("explicit")?.ToLowerInvariant() switch
            {
                "true" or "yes" or "explicit" or "1" => true,
                "false" or "no" or "clean" or "0" => false,
                _ => null
            },
            EpisodeType = type is "full" or "trailer" or "bonus" ? type : null
        };
    }

    // iTunes allows seconds, MM:SS and HH:MM:SS, including durations longer than a day.
    private static double? PodcastDuration(string? value)
    {
        if (value == null) return null;
        var parts = value.Split(':');
        if (parts.Length > 3) return null;
        double total = 0;
        for (var i = 0; i < parts.Length; i++)
        {
            var style = i == parts.Length - 1 ? NumberStyles.AllowDecimalPoint : NumberStyles.None;
            if (!double.TryParse(parts[i], style, CultureInfo.InvariantCulture, out var part)
                || !double.IsFinite(part) || part < 0 || (i > 0 && part >= 60)) return null;
            total = total * 60 + part;
        }
        return total > 0 && double.IsFinite(total) ? total : null;
    }
}
