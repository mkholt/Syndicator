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

    [Fact]
    public void AtomCollectsAuthorsCategoriesEnclosuresAndHtmlReplies()
    {
        const string atom = """
            <feed xmlns="http://www.w3.org/2005/Atom" xml:base="../articles/">
              <author><name>Editor</name></author><author><name>Desk</name></author><rights>Publisher</rights>
              <entry><id>one</id>
                <author><name> Alice </name><email>alice@example.org</email></author>
                <author><email>bob@example.org</email></author><author><name>ALICE</name></author>
                <category term="sci" label="Science"/><category term="science"/><category term="Space"/>
                <rights> Authors </rights>
                <link rel="enclosure" href="episode.mp3" xml:base="audio/" type="audio/mpeg" length="1234" title="Episode"/>
                <link rel="enclosure" href="audio/episode.mp3"/><link rel="enclosure" href="/notes.pdf" length="oops"/>
                <link rel="replies" href="comments.atom" type="application/atom+xml"/>
                <link rel="replies" href="comments" type="text/html"/>
                <link rel="alternate" href="story"/>
              </entry>
              <entry><id>two</id></entry>
            </feed>
            """;
        var items = Parse(atom, FeedUri);
        Assert.Equal("https://example.org/articles/story", items[0].Link);
        Assert.Equal("Alice, bob@example.org", items[0].Author);
        var metadata = items[0].Metadata!;
        Assert.Equal(["Alice", "bob@example.org"], metadata.Authors);
        Assert.Equal(["Science", "Space"], metadata.Categories);
        Assert.Equal("Authors", metadata.Rights);
        Assert.Equal("https://example.org/articles/comments", metadata.Comments);
        Assert.Equal(2, metadata.Attachments.Length);
        var audio = metadata.Attachments[0];
        Assert.Equal("https://example.org/articles/audio/episode.mp3", audio.Url);
        Assert.Equal("audio/mpeg", audio.MimeType);
        Assert.Equal("Episode", audio.Title);
        Assert.Equal(1234, audio.Size);
        Assert.Equal("https://example.org/notes.pdf", metadata.Attachments[1].Url);
        Assert.Null(metadata.Attachments[1].Size);
        Assert.Equal("Editor, Desk", items[1].Author);
        Assert.Equal(["Editor", "Desk"], items[1].Metadata!.Authors);
        Assert.Equal("Publisher", items[1].Metadata!.Rights);
    }

    [Fact]
    public void RssMergesEnclosuresWithMediaGroupsAndDublinCore()
    {
        const string rss = """
            <rss version="2.0" xmlns:m="http://search.yahoo.com/mrss/" xmlns:dc="http://purl.org/dc/elements/1.1/"
                 xmlns:terms="http://purl.org/dc/terms/">
              <channel><copyright>Publisher</copyright>
                <item xml:base="../shows/"><guid isPermaLink="false">episode</guid>
                  <dc:creator> A </dc:creator><terms:creator>B</terms:creator><dc:creator>a</dc:creator>
                  <category> News </category><dc:subject>news</dc:subject><terms:subject>Radio</terms:subject>
                  <dc:rights>CC BY</dc:rights><comments xml:base="forum/">thread</comments>
                  <enclosure url="media/a.mp3" type="audio/mpeg" length="3000000000"/>
                  <m:group xml:base="media/">
                    <m:title>Show</m:title><m:category>Interviews</m:category>
                    <m:content url="./a.mp3" duration="12.5"><m:title> Audio </m:title></m:content>
                    <m:content url="video.mp4" type="video/mp4" fileSize="2345" duration="24">
                      <m:thumbnail xml:base="../images/" url="cover.jpg"/>
                    </m:content>
                  </m:group>
                  <m:thumbnail url="other.jpg"/>
                </item>
                <item><guid isPermaLink="false">next</guid><author>Writer</author><author>Other</author>
                  <enclosure url="next.mp3" length="-1"/></item>
              </channel>
            </rss>
            """;
        var items = Parse(rss, FeedUri);
        Assert.Equal("A, B", items[0].Author);
        var metadata = items[0].Metadata!;
        Assert.Equal(["A", "B"], metadata.Authors);
        Assert.Equal(["News", "Radio", "Interviews"], metadata.Categories);
        Assert.Equal("CC BY", metadata.Rights);
        Assert.Equal("https://example.org/shows/forum/thread", metadata.Comments);
        Assert.Equal("https://example.org/shows/images/cover.jpg", metadata.Thumbnail);
        Assert.Equal(2, metadata.Attachments.Length);
        var audio = metadata.Attachments[0];
        Assert.Equal("https://example.org/shows/media/a.mp3", audio.Url);
        Assert.Equal("Audio", audio.Title);
        Assert.Equal("audio/mpeg", audio.MimeType);
        Assert.Equal(3000000000L, audio.Size);
        Assert.Equal(12.5, audio.DurationSeconds);
        var video = metadata.Attachments[1];
        Assert.Equal("https://example.org/shows/media/video.mp4", video.Url);
        Assert.Equal("Show", video.Title);
        Assert.Equal("video/mp4", video.MimeType);
        Assert.Equal(2345, video.Size);
        Assert.Equal(24, video.DurationSeconds);
        Assert.Equal("Writer, Other", items[1].Author);
        Assert.Equal("Publisher", items[1].Metadata!.Rights);
        Assert.Null(Assert.Single(items[1].Metadata!.Attachments).Size);
    }

    [Fact]
    public void MetadataRejectsUnsafeAndUnresolvedUrlsAndInvalidMediaNumbers()
    {
        const string rss = """
            <rss version="2.0" xmlns:media="http://search.yahoo.com/mrss/"><channel>
              <item><guid isPermaLink="false">one</guid>
                <comments>javascript:bad()</comments><media:thumbnail url="data:text/plain,bad"/>
                <enclosure url="file:///bad"/><media:content url="https://user:pass@example.org/bad"/>
                <media:content url="unresolved"/><media:content url="ftp://example.org/file"/>
              </item>
              <item><guid isPermaLink="false">two</guid>
                <media:thumbnail url="https://cdn.example.org/cover"/>
                <media:content url="https://cdn.example.org/a" duration="Infinity" fileSize="-123"/>
                <media:content url="https://cdn.example.org/A" duration="NaN" fileSize="bad"/>
              </item>
            </channel></rss>
            """;
        var items = Parse(rss);
        Assert.Null(items[0].Metadata);
        var metadata = items[1].Metadata!;
        Assert.Equal("https://cdn.example.org/cover", metadata.Thumbnail);
        Assert.Equal(2, metadata.Attachments.Length);
        Assert.All(metadata.Attachments, file =>
        {
            Assert.Null(file.Size);
            Assert.Null(file.DurationSeconds);
        });
    }
}
