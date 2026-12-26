using System.ServiceModel.Syndication;
using AngleSharp.Html.Parser;

namespace Syndicator.Services;

public sealed class ImageService(FeedHttp http)
{
    public (string, byte[]) LoadImage(string feedIcon)
    {
        var parts = feedIcon.Split(';');
        return (parts[0], Convert.FromBase64String(parts[1]));
    }

    public async Task<string?> FindIcon(SyndicationFeed source, CancellationToken token)
    {
        try
        {
            if (source.ImageUrl is { IsAbsoluteUri: true } image && await Image(image, token) is { } icon)
                return icon;
            var site = source.Links.FirstOrDefault(l => l.Uri?.IsAbsoluteUri == true)?.Uri ?? source.BaseUri;
            if (site?.IsAbsoluteUri != true) return null;
            var root = new Uri(site, "/");
            if (await Image(new Uri(root, "favicon.ico"), token) is { } favicon) return favicon;
            var page = await http.Get(root, null, token);
            using var html = new MemoryStream(page.Body);
            using var document = await new HtmlParser().ParseDocumentAsync(html, token);
            var href = document.QuerySelector("link[rel=icon]")?.GetAttribute("href");
            return href == null ? null : await Image(new Uri(root, href), token);
        }
        catch (Exception) when (!token.IsCancellationRequested) { return null; }
    }

    private async Task<string?> Image(Uri uri, CancellationToken token)
    {
        try
        {
            var result = await http.Get(uri, null, token);
            return result.Body.Length > 0 && result.MediaType is "image/png" or "image/jpeg" or "image/gif" or "image/webp" or "image/x-icon" or "image/vnd.microsoft.icon"
                ? $"{result.MediaType};{Convert.ToBase64String(result.Body)}" : null;
        }
        catch (Exception) when (!token.IsCancellationRequested) { return null; }
    }
}
