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
}
