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
    public void ArticleAllowlistPreservesTextButRemovesPublisherPresentationAndControls()
    {
        const string rss = """
            <rss version="2.0"><channel><item><guid isPermaLink="false">one</guid>
              <description><![CDATA[<p class="banner" id="heading" style="color:red"><em>Read</em></p><input type="text">]]></description>
            </item></channel></rss>
            """;
        Assert.Equal("<p><em>Read</em></p>", Assert.Single(Parse(rss, FeedUri)).Content);
    }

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

    [Theory]
    [InlineData("0.91")]
    [InlineData("0.92")]
    [InlineData("0.93")]
    [InlineData("0.94")]
    public void LegacyRssReusesArticleMapping(string version)
    {
        var rss = $"""
            <rss version="{version}"><channel><title>Archive</title><link>https://example.org/</link>
              <description>News</description><item><title>From the archive</title><link>../story</link>
              <description><![CDATA[<b onclick="bad()">News</b><script>bad()</script>]]></description>
              <pubDate>Sun, 01 Jan 2006 01:30:00 GMT</pubDate></item></channel></rss>
            """;
        var item = Assert.Single(Parse(rss, FeedUri));
        Assert.Equal("From the archive", item.Title);
        Assert.Equal("https://example.org/story", item.Link);
        Assert.Equal("<b>News</b>", item.Content);
        Assert.Equal(new DateTime(2006, 1, 1, 1, 30, 0, DateTimeKind.Utc), item.Datetime);
        Assert.Equal(item.UniqueId, Assert.Single(Parse(rss, FeedUri)).UniqueId);
    }

    [Fact]
    public void RdfOrdersBySequenceAndPreservesIdentityExtensionsAndChannelData()
    {
        const string rdf = """
            <r:RDF xmlns:r="http://www.w3.org/1999/02/22-rdf-syntax-ns#" xmlns="http://purl.org/rss/1.0/"
                xmlns:dc="http://purl.org/dc/elements/1.1/" xmlns:body="http://purl.org/rss/1.0/modules/content/"
                xml:base="../archive/">
              <channel r:about="news.rdf"><title>Archive</title><link>https://example.org/</link>
                <dc:creator>Editor</dc:creator><image r:resource="logo.png"/>
                <items><r:Seq><r:li r:resource="posts/b"/><r:li r:resource="missing"/>
                  <r:li r:resource="urn:story:a"/><r:li r:resource="posts/b"/></r:Seq></items>
              </channel>
              <image r:about="logo.png"><url>https://example.org/logo.png</url><title>Logo</title></image>
              <item r:about="urn:story:a"><title>A</title><link>a.html</link><description>Short</description></item>
              <item xml:base="posts/" r:about="b"><title>B</title><link>story-b</link>
                <dc:date>2004-05-01T11:00:00+01:00</dc:date><dc:creator>Writer</dc:creator>
                <dc:subject>Travel</dc:subject><dc:rights>CC BY</dc:rights><description>Preview</description>
                <body:encoded><![CDATA[<a href="more">Full</a><script>bad()</script>]]></body:encoded>
              </item>
              <item r:about="urn:story:a"><title>Duplicate</title></item>
              <item><dc:identifier>third</dc:identifier><dc:title>C</dc:title><dc:description>Notes</dc:description></item>
              <item r:about="last"><title>Last</title></item>
            </r:RDF>
            """;
        var parser = new FeedParser(new HtmlSanitizer());
        var (source, items) = parser.Parse(1, Encoding.UTF8.GetBytes(rdf), default, FeedUri);
        Assert.Equal("Archive", source.Title.Text);
        Assert.Equal("https://example.org/archive/news.rdf", source.Id);
        Assert.Equal("https://example.org/logo.png", source.ImageUrl.AbsoluteUri);
        Assert.Equal(["B", "A", "C", "Last"], items.Select(i => i.Title));
        Assert.Equal("https://example.org/archive/posts/b", items[0].UniqueId);
        Assert.Equal("https://example.org/archive/posts/story-b", items[0].Link);
        Assert.Equal("Writer", items[0].Author);
        Assert.Equal(new DateTime(2004, 5, 1, 10, 0, 0, DateTimeKind.Utc), items[0].Datetime);
        Assert.Equal("Travel", Assert.Single(items[0].Metadata!.Categories));
        Assert.Equal("CC BY", items[0].Metadata!.Rights);
        Assert.Equal("<a href=\"https://example.org/archive/posts/more\">Full</a>", items[0].Content);
        Assert.Equal("urn:story:a", items[1].UniqueId);
        Assert.Equal("https://example.org/archive/a.html", items[1].Link);
        Assert.Equal("Editor", items[1].Author);
        Assert.Equal("third", items[2].UniqueId);
        Assert.Equal("Notes", items[2].Content);
        Assert.Equal("https://example.org/archive/last", items[3].Link);
    }

    [Fact]
    public void PrefixedRdfResolvesFragmentIdsWithoutInheritingChannelBase()
    {
        const string rdf = """
            <rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#" xmlns:s="http://purl.org/rss/1.0/">
              <s:channel xml:base="https://other.test/"/>
              <s:item rdf:ID="article"><s:title>Story</s:title><s:link>read</s:link></s:item>
            </rdf:RDF>
            """;
        var item = Assert.Single(Parse(rdf, FeedUri));
        Assert.Equal("https://example.org/feeds/news.xml#article", item.UniqueId);
        Assert.Equal("https://example.org/feeds/read", item.Link);
    }

    [Fact]
    public void PodcastUsesEpisodeValuesAndFallsBackToShowMetadata()
    {
        const string rss = """
            <rss version="2.0" xmlns:p="http://www.itunes.com/dtds/podcast-1.0.dtd">
              <channel><p:author>Show host</p:author><p:explicit>yes</p:explicit>
                <p:image href="/show.jpg"/><p:category text="Arts"><p:category text="Books"/></p:category>
                <item xml:base="../episodes/"><guid isPermaLink="false">one</guid>
                  <p:author>Guest</p:author><p:author>Host</p:author><p:duration>01:02:03</p:duration>
                  <p:episode>12</p:episode><p:season>2</p:season><p:episodeType>Bonus</p:episodeType>
                  <p:image xml:base="covers/" href="one.jpg"/><p:explicit>clean</p:explicit>
                  <p:summary><![CDATA[<a href="notes">Details</a><script>bad()</script>]]></p:summary>
                  <enclosure url="one.mp3" type="audio/mpeg" length="1024"/>
                  <enclosure url="notes.pdf" type="application/pdf"/>
                </item>
                <item><guid isPermaLink="false">two</guid><p:image href="javascript:bad()"/>
                  <description>Article</description><p:summary>Other</p:summary><p:category text="Music"/></item>
              </channel>
            </rss>
            """;
        var items = Parse(rss, FeedUri);
        Assert.Equal("Guest, Host", items[0].Author);
        Assert.Equal("<a href=\"https://example.org/episodes/notes\">Details</a>", items[0].Content);
        var first = items[0].Metadata!;
        Assert.Equal(["Arts", "Books"], first.Categories);
        Assert.Equal("https://example.org/episodes/covers/one.jpg", first.Thumbnail);
        Assert.Equal(12, first.Episode);
        Assert.Equal(2, first.Season);
        Assert.Equal("bonus", first.EpisodeType);
        Assert.False(first.Explicit);
        Assert.Equal(3723, first.Attachments[0].DurationSeconds);
        Assert.Null(first.Attachments[1].DurationSeconds);
        Assert.Equal("Show host", items[1].Author);
        Assert.Equal("Article", items[1].Content);
        var second = items[1].Metadata!;
        Assert.Equal("Music", Assert.Single(second.Categories));
        Assert.Equal("https://example.org/show.jpg", second.Thumbnail);
        Assert.True(second.Explicit);
        Assert.Null(second.Episode);
    }

    [Theory]
    [InlineData("90", 90d)]
    [InlineData("12:34", 754d)]
    [InlineData("25:00:00", 90000d)]
    [InlineData("3.5", 3.5)]
    [InlineData("01:99", null)]
    [InlineData("-1", null)]
    [InlineData("NaN", null)]
    [InlineData("bad", null)]
    public void PodcastParsesDurationAndIgnoresInvalidFields(string duration, double? expected)
    {
        var rss = $"""
            <rss version="2.0" xmlns:i="https://www.itunes.com/dtds/podcast-1.0.dtd"><channel><item>
              <i:duration>{duration}</i:duration><i:season>-1</i:season><i:episode>bad</i:episode>
              <i:episodeType>unknown</i:episodeType><i:explicit>maybe</i:explicit>
              <enclosure url="file.mp3" type="audio/mpeg"/>
            </item></channel></rss>
            """;
        var metadata = Assert.Single(Parse(rss, FeedUri)).Metadata!;
        Assert.Equal(expected, Assert.Single(metadata.Attachments).DurationSeconds);
        Assert.Null(metadata.Episode);
        Assert.Null(metadata.Season);
        Assert.Null(metadata.EpisodeType);
        Assert.Null(metadata.Explicit);
    }

    [Fact]
    public void LegacyFeedsStillRejectDtdAndExcessiveDepthOrEntryCounts()
    {
        Assert.Throws<System.Xml.XmlException>(() => Parse("<!DOCTYPE rss><rss version='0.91'><channel/></rss>"));
        var deep = string.Concat(Enumerable.Repeat("<a>", 130)) + string.Concat(Enumerable.Repeat("</a>", 130));
        Assert.Throws<System.Xml.XmlException>(() => Parse($"<rss version='0.92'><channel>{deep}</channel></rss>"));
        var many = string.Concat(Enumerable.Repeat("<item/>", 10001));
        Assert.Throws<System.Xml.XmlException>(() => Parse($"""
            <r:RDF xmlns:r="http://www.w3.org/1999/02/22-rdf-syntax-ns#" xmlns="http://purl.org/rss/1.0/">
              <channel/>{many}
            </r:RDF>
            """));
    }
}
