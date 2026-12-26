using System.Text;
using Ganss.Xss;
using Syndicator.Services;

namespace Syndicator.Tests;

public class JsonFeedTests
{
    private static readonly Uri FeedUri = new("https://example.org/news/feed.json");
    private readonly FeedParser parser = new(new HtmlSanitizer());

    [Fact]
    public void Json11PreservesRichContentMetadataAndFirstIdentity()
    {
        const string json = """
            {
              "version":"https://jsonfeed.org/version/1.1", "title":"Example", "home_page_url":"/", "icon":"/logo.png",
              "authors":[{"name":"Editor"}], "items":[
                {"id":"1", "url":"story", "title":"Article", "authors":[{"name":"Ana"},{"name":"Sam"}],
                 "content_html":"<p onclick='bad()'>Hello</p><script>bad()</script>","content_text":"Plain",
                 "date_published":"2026-02-01T12:00:00+02:00", "date_modified":"2026-02-03T10:00:00Z",
                 "tags":["Travel","Travel"], "image":"/photo.jpg",
                 "attachments":[{"url":"episode.mp3","mime_type":"audio/mpeg","size_in_bytes":245,"duration_in_seconds":12.5},
                                {"url":"javascript:bad()"}]},
                {"id":"1","content_text":"Ignored"},
                {"id":"2","external_url":"javascript:bad()","content_text":"<b>literal</b>\ntext"}
              ]
            }
            """;
        var (feed, items) = parser.Parse(1, Encoding.UTF8.GetBytes("\uFEFF \n" + json), default, FeedUri);
        Assert.Equal("https://example.org/logo.png", feed.ImageUrl.AbsoluteUri);
        Assert.Equal(2, items.Length);
        var item = items[0];
        Assert.Equal("https://example.org/news/story", item.Link);
        Assert.Equal("<p>Hello</p>", item.Content);
        Assert.Equal("Ana, Sam", item.Author);
        Assert.Equal(10, item.Datetime.Hour);
        Assert.Equal(3, item.UpdateTime.Day);
        Assert.Equal("Travel", Assert.Single(item.Metadata!.Categories));
        Assert.Equal("https://example.org/photo.jpg", item.Metadata.Thumbnail);
        var file = Assert.Single(item.Metadata.Attachments);
        Assert.Equal("https://example.org/news/episode.mp3", file.Url);
        Assert.Equal(245, file.Size);
        Assert.Equal(12.5, file.DurationSeconds);
        Assert.Equal("Editor", items[1].Author);
        Assert.Null(items[1].Link);
        Assert.Equal("&lt;b&gt;literal&lt;/b&gt;<br>text", items[1].Content);
    }

    [Fact]
    public void RejectsUnknownOrMalformedJsonAndHonorsLimits()
    {
        const string start = "{\"version\":\"https://jsonfeed.org/version/1\",\"items\":[";
        foreach (var body in new[] { "{}", "{broken", start + "{}]}",
            start + string.Join(',', Enumerable.Repeat("{\"id\":\"1\"}", 10001)) + "]}",
            start + new string('[', 130) + new string(']', 130) + "]}" })
            Assert.Throws<FormatException>(() => parser.Parse(1, Encoding.UTF8.GetBytes(body), default));
        Assert.Throws<OperationCanceledException>(() => parser.Parse(1, "{}"u8.ToArray(), new CancellationToken(true)));
    }
}
