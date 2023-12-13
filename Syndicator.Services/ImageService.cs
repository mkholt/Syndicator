using AngleSharp.Html.Parser;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Syndicator.Data;
using Syndicator.Data.Models;
using System.Net.Http.Headers;

namespace Syndicator.Services
{
    public class ImageService
    {
        private readonly HttpClient _httpClient;
        private readonly SyndicatorContext _context;
        private readonly ILogger<ImageService> _log;

        public ImageService(IHttpClientFactory httpClientFactory, SyndicatorContext context, ILogger<ImageService> logger)
        {
            _httpClient = httpClientFactory.CreateClient();
            _context = context;
            _log = logger;
        }

        public async Task<bool> UpdateIconByUrl(int feedId, string? url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;

            var image = await FetchImage(url);
            if (image is null) return false;

            return await StoreImage(feedId, image);
        }

        public async Task<bool> UpdateIconByFavicon(int feedId, string? url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;

            var uri = new Uri(url);
            var authority = uri.GetLeftPart(UriPartial.Authority);
            if (authority is null) return false;

            var image = await FetchImage($"{authority}/favicon.ico") ?? await GetIconLink(authority);
            if (image is null)
            {
                return false;
            }

            return await StoreImage(feedId, image);
        }

        public (string, byte[]) LoadImage(string feedIcon)
        {
            var parts = feedIcon.Split(";");

            return (parts[0], Convert.FromBase64String(parts[1]));
        }

        private async Task<string?> FetchImage(string url)
        {
            try
            {
                var resp = await _httpClient.GetAsync(url);
                if (!resp.IsSuccessStatusCode) return null;

                var contentType = resp.Content.Headers.ContentType?.MediaType;
                var content = await resp.Content.ReadAsByteArrayAsync();
                if (content.Length == 0) return null;

                return $"{contentType ?? "image/unknown"};{Convert.ToBase64String(content)}";
            }
            catch (Exception e)
            {
                _log.LogError(e, "Could not fetch image for feed on url: {url}", url);
                return null;
            }
        }

        private async Task<string?> GetIconLink(string url)
        {
            var resp = await _httpClient.GetStringAsync(url);
            var parser = new HtmlParser();
            var document = await parser.ParseDocumentAsync(resp);
            var iconLink = document.All.Where(m => m.LocalName == "link" && m.GetAttribute("rel") == "icon").Select(m => m.GetAttribute("href")).FirstOrDefault();
            if (iconLink == null) return null;

            return await FetchImage($"{url}/{iconLink}");
        }

        private async Task<bool> StoreImage(int feedId, string image)
        {
            try
            {
                var feed = await _context.Feeds
                    .FirstOrDefaultAsync(f => f.FeedId == feedId);
                
                if (feed is null) return false;

                feed.Icon = image;

                await _context.SaveChangesAsync();

                return true;
            }
            catch (Exception e)
            {
                _log.LogError(e, "Could not store image for feed with id: {id}", feedId);
                return false;
            }
        }
    }
}
