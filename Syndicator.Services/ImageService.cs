using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Syndicator.Data;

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
            return await StoreImage(feedId, image);
        }

        public async Task<bool> UpdateIconByFavicon(int feedId, string? url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;

            var uri = new Uri(url);
            var authority = uri.GetLeftPart(UriPartial.Authority);
            if (authority is null) return false;

            var image = await FetchImage($"{authority}/favicon.ico");
            return await StoreImage(feedId, image);
        }

        private async Task<byte[]> FetchImage(string url)
        {
            try
            {
                return await _httpClient.GetByteArrayAsync(url);
            }
            catch (Exception e)
            {
                _log.LogError(e, "Could not fetch image for feed on url: {url}", url);
                return Array.Empty<byte>();
            }
        }

        private async Task<bool> StoreImage(int feedId, byte[] image)
        {
            if (image.Length == 0) return false;

            try
            {
                var imageString = Convert.ToBase64String(image);

                var dbFeed = await _context.Feeds
                    .FirstOrDefaultAsync(f => f.FeedId == feedId);
                if (dbFeed is null) return false;

                dbFeed.Icon = imageString;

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
