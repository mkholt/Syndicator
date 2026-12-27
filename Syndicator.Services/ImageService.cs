using SkiaSharp;
using System.ServiceModel.Syndication;
using AngleSharp.Html.Parser;

namespace Syndicator.Services;

public sealed class ImageService(FeedHttp http)
{
    private const string Prefix = "png-v1;";

    public byte[]? LoadImage(string feedIcon)
    {
        // Older rows contain the publisher's MIME type and original bytes.
        var parts = feedIcon.Split(';', 2);
        if (parts.Length != 2 || parts[1].Length > 700000) return null;
        try
        {
            var bytes = Convert.FromBase64String(parts[1]);
            return feedIcon.StartsWith(Prefix, StringComparison.Ordinal) ? bytes : Normalize(bytes);
        }
        catch (FormatException) { return null; }
    }

    private static byte[]? Normalize(byte[] bytes)
    {
        // FeedHttp also limits the download before buffering. Check the actual format
        // and pixel budget before allocating a single frame, including for legacy rows.
        if (bytes.Length is 0 or > 512 * 1024) return null;
        using var stream = new MemoryStream(bytes, writable: false);
        using var codec = SKCodec.Create(stream);
        if (codec == null || codec.EncodedFormat is not (SKEncodedImageFormat.Png or SKEncodedImageFormat.Jpeg
            or SKEncodedImageFormat.Gif or SKEncodedImageFormat.Webp or SKEncodedImageFormat.Ico)) return null;
        var (width, height) = (codec.Info.Width, codec.Info.Height);
        if (width is <= 0 or > 2048 || height is <= 0 or > 2048 || width * height > 2_000_000) return null;
        using var image = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        if (codec.GetPixels(image.Info, image.GetPixels()) != SKCodecResult.Success) return null;
        var scale = Math.Min(1, 128d / Math.Max(width, height));
        var size = new SKSizeI(Math.Max(1, (int)(width * scale)), Math.Max(1, (int)(height * scale)));
        using var resized = image.Resize(size, new SKSamplingOptions(SKFilterMode.Linear));
        using var png = resized?.Encode(SKEncodedImageFormat.Png, 100);
        return png?.ToArray();
    }

    public async Task<string?> FindIcon(SyndicationFeed source, CancellationToken token)
    {
        try
        {
            if (source.ImageUrl is { IsAbsoluteUri: true } image && await DownloadIcon(image, token) is { } icon)
                return icon;
            var site = source.Links.FirstOrDefault(l => l.Uri?.IsAbsoluteUri == true)?.Uri ?? source.BaseUri;
            if (site?.IsAbsoluteUri != true) return null;
            var root = new Uri(site, "/");
            if (await DownloadIcon(new Uri(root, "favicon.ico"), token) is { } favicon) return favicon;
            var page = await http.Get(root, null, token);
            using var html = new MemoryStream(page.Body);
            using var document = await new HtmlParser().ParseDocumentAsync(html, token);
            var href = document.QuerySelector("link[rel=icon]")?.GetAttribute("href");
            return href == null ? null : await DownloadIcon(new Uri(root, href), token);
        }
        catch (Exception) when (!token.IsCancellationRequested) { return null; }
    }

    private async Task<string?> DownloadIcon(Uri uri, CancellationToken token)
    {
        try
        {
            var result = await http.Get(uri, null, token);
            if (result.MediaType is not ("image/png" or "image/jpeg" or "image/gif"
                or "image/webp" or "image/x-icon" or "image/vnd.microsoft.icon")) return null;
            return Normalize(result.Body) is { } png ? Prefix + Convert.ToBase64String(png) : null;
        }
        catch (Exception) when (!token.IsCancellationRequested) { return null; }
    }
}
