using System.Text;
using Ganss.Xss;
using Syndicator.Services;

namespace Syndicator.Tests;

public class FeedParserTests
{
    [Theory]
    [InlineData("", "Preview")]
    [InlineData("<body:encoded>   </body:encoded>", "Preview")]
    [InlineData("<body:encoded><![CDATA[<script>alert(1)</script>]]></body:encoded>", "Preview")]
    [InlineData("<body:encoded><![CDATA[<p onclick='bad()'>Full text</p>]]></body:encoded>", "<p>Full text</p>")]
    public void RssPrefersSanitizedFullContentOverDescription(string extension, string expected)
    {
        var rss = $"""
            <rss version="2.0" xmlns:body="http://purl.org/rss/1.0/modules/content/">
              <channel><item>
                <guid isPermaLink="false">article</guid>
                <description>Preview</description>
                {extension}
              </item></channel>
            </rss>
            """;
        var parser = new FeedParser(new HtmlSanitizer());
        var result = parser.Parse(1, Encoding.UTF8.GetBytes(rss), default);
        Assert.Equal(expected, Assert.Single(result.Items).Content);
    }

    private static readonly Uri FeedUri = new("https://example.org/feeds/news.xml");

    private static Syndicator.Data.Models.Item[] Parse(string xml, Uri? feedUri = null) =>
        new FeedParser(new HtmlSanitizer()).Parse(42, Encoding.UTF8.GetBytes(xml), default, feedUri).Items;

    [Fact]
    public void AtomResolvesNestedBasesAndPrefersHtmlAlternate()
    {
        const string atom = """
            <feed xmlns="http://www.w3.org/2005/Atom" xml:base="../magazine/">
              <author><name>Editors</name></author>
              <entry xml:base="2025/">
                <id>article:1</id><title>One</title>
                <link rel="self" href="one.atom"/>
                <link rel="enclosure" href="audio.mp3"/>
                <link rel="alternate" type="application/json" href="one.json"/>
                <link rel="alternate" type="TEXT/HTML; charset=UTF-8" xml:base="posts/" href="one?q=2#start"/>
                <author><name> </name></author><author><name> Guest </name><email>guest@example.org</email></author>
                <published>2025-02-01T01:30:00+02:00</published><updated>2025-02-03T10:00:00Z</updated>
                <content type="html" xml:base="assets/"><![CDATA[<img src="photo.jpg" onerror="bad()"><a href="../two">Next</a>]]></content>
              </entry>
              <entry><id>article:2</id><link rel="related" href="other"/><link href="two"/>
                <updated>2025-02-04T10:00:00-05:00</updated><summary>Preview</summary>
              </entry>
            </feed>
            """;
        var items = Parse(atom, FeedUri);
        Assert.Equal(2, items.Length);
        var first = items[0];
        Assert.Equal("article:1", first.UniqueId);
        Assert.Equal("https://example.org/magazine/2025/posts/one?q=2#start", first.Link);
        Assert.Equal("Guest", first.Author);
        Assert.Equal(new DateTime(2025, 1, 31, 23, 30, 0, DateTimeKind.Utc), first.Datetime);
        Assert.Equal(new DateTime(2025, 2, 3, 10, 0, 0, DateTimeKind.Utc), first.UpdateTime);
        Assert.Contains("https://example.org/magazine/2025/assets/photo.jpg", first.Content);
        Assert.Contains("https://example.org/magazine/2025/two", first.Content);
        Assert.DoesNotContain("onerror", first.Content);
        Assert.Equal("https://example.org/magazine/two", items[1].Link);
        Assert.Equal("Editors", items[1].Author);
        Assert.Equal(new DateTime(2025, 2, 4, 15, 0, 0, DateTimeKind.Utc), items[1].Datetime);
        Assert.Equal(items[1].Datetime, items[1].UpdateTime);
    }

    [Fact]
    public void FeedUrlResolvesItemsWithoutAdvertisingASiteForIconDiscovery()
    {
        const string rss = """
            <rss version="2.0"><channel><item><title>Post</title><link>../post</link>
              <description><![CDATA[<a href="related">More</a><img src="/hero.jpg">]]></description>
            </item></channel></rss>
            """;
        var parser = new FeedParser(new HtmlSanitizer());
        var result = parser.Parse(1, Encoding.UTF8.GetBytes(rss), default, FeedUri);
        Assert.Null(result.Source.BaseUri);
        Assert.Empty(result.Source.Links);
        var item = Assert.Single(result.Items);
        Assert.Equal("https://example.org/post", item.Link);
        Assert.Contains("https://example.org/feeds/related", item.Content);
        Assert.Contains("https://example.org/hero.jpg", item.Content);
        Assert.Equal(item.UniqueId, Assert.Single(Parse(rss, FeedUri)).UniqueId);
    }

    [Fact]
    public void RssSupportsDeclaredBaseDublinCoreAndPublisherFallbacks()
    {
        const string rss = """
            <rss version="2.0" xml:base="https://publisher.test/news/" xmlns:dc="http://purl.org/dc/elements/1.1/"
                 xmlns:content="http://purl.org/rss/1.0/modules/content/">
              <channel><managingEditor>editor@example.org</managingEditor>
                <item xml:base="local/"><guid isPermaLink="false">one</guid><link>report</link>
                  <dc:creator> Reporter </dc:creator><dc:date>2024-03-05T11:00:00+01:00</dc:date>
                  <content:encoded xml:base="../images/"><![CDATA[<img src="photo.jpg">]]></content:encoded>
                </item>
                <item><guid isPermaLink="false">two</guid><author>writer@example.org</author><dc:creator>Other</dc:creator>
                  <pubDate>Thu, 07 Mar 2024 08:30:00 -0500</pubDate></item>
                <item><pubDate>bad</pubDate><description>Undated</description></item>
              </channel>
            </rss>
            """;
        var items = Parse(rss);
        Assert.Equal(3, items.Length);
        Assert.Equal("Reporter", items[0].Author);
        Assert.Equal("https://publisher.test/news/local/report", items[0].Link);
        Assert.Contains("https://publisher.test/news/images/photo.jpg", items[0].Content);
        Assert.Equal(new DateTime(2024, 3, 5, 10, 0, 0, DateTimeKind.Utc), items[0].Datetime);
        Assert.Equal("writer@example.org", items[1].Author);
        Assert.Equal(new DateTime(2024, 3, 7, 13, 30, 0, DateTimeKind.Utc), items[1].Datetime);
        Assert.Equal(default(DateTimeOffset).UtcDateTime, items[1].UpdateTime);
        Assert.Equal("editor@example.org", items[2].Author);
        Assert.Equal(DateTime.UnixEpoch, items[2].Datetime);
        Assert.Equal(default(DateTimeOffset).UtcDateTime, items[2].UpdateTime);
    }

    [Theory]
    [InlineData("<content src='https://external.test/page' type='text/html'/>")]
    [InlineData("<content type='html'>&lt;script&gt;bad()&lt;/script&gt;</content>")]
    [InlineData("<content type='application/xml'><script>bad()</script></content>")]
    [InlineData("<content>   </content>")]
    public void AtomUnreadableContentUsesSanitizedSummary(string content)
    {
        var atom = $"""
            <feed xmlns="http://www.w3.org/2005/Atom"><entry><id>one</id>{content}
              <summary type="html"><![CDATA[<b onclick="bad()">Preview</b>]]></summary>
            </entry></feed>
            """;
        Assert.Equal("<b>Preview</b>", Assert.Single(Parse(atom)).Content);
    }

    [Theory]
    [InlineData("application/xml")]
    [InlineData("application/xhtml+xml")]
    [InlineData("xhtml")]
    public void AtomInlineMarkupPreservesFormattingButNotScripts(string type)
    {
        var atom = $"""
            <feed xmlns="http://www.w3.org/2005/Atom"><entry><id>one</id>
              <content type="{type}"><div xmlns="http://www.w3.org/1999/xhtml"><p><strong>Read</strong>
                <a href="more" onclick="bad()">More</a><script>bad()</script></p></div></content>
              <summary>Preview</summary>
            </entry></feed>
            """;
        var content = Assert.Single(Parse(atom, FeedUri)).Content;
        Assert.Contains("<strong>Read</strong>", content);
        Assert.Contains("https://example.org/feeds/more", content);
        Assert.DoesNotContain("bad", content);
    }

    [Fact]
    public void AtomSkipsNonArticleUrlsAndHandlesMissingOrMalformedMetadata()
    {
        const string atom = """
            <feed xmlns="http://www.w3.org/2005/Atom"><author><email>feed@example.org</email></author>
              <entry><link rel="self" href="feed"/><link rel="enclosure" href="clip"/><link href="javascript:bad()"/>
                <source><author><email>source@example.org</email></author></source>
                <published>invalid</published><updated>2024-01-01T00:00:00Z</updated>
                <content type="text">&lt;b&gt;literal&lt;/b&gt;</content>
              </entry>
              <entry><id>two</id><updated>bad</updated><content src="elsewhere"/></entry>
            </feed>
            """;
        var items = Parse(atom, FeedUri);
        Assert.Null(items[0].Link);
        Assert.Equal("(untitled)", items[0].Title);
        Assert.Equal("source@example.org", items[0].Author);
        Assert.Equal("&lt;b&gt;literal&lt;/b&gt;", items[0].Content);
        Assert.Equal(new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc), items[0].Datetime);
        Assert.Equal("feed@example.org", items[1].Author);
        Assert.Null(items[1].Content);
        Assert.Equal(default(DateTimeOffset).UtcDateTime, items[1].UpdateTime);
    }
}
