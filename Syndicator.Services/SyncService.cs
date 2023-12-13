using System.ServiceModel.Syndication;
using System.Xml;
using System.Text;
using System.Security.Cryptography;
using Ganss.Xss;
using Microsoft.Extensions.Logging;
using Syndicator.Data;
using Syndicator.Data.Models;
using DBSyncStatus = Syndicator.Data.Models.SyncStatus;
using SyncStatus = Syndicator.Models.DTO.SyncStatus;

namespace Syndicator.Services
{
    public class SyncService
    {
        private readonly UserService _userService;
        private readonly SyndicatorContext _context;
        private readonly HtmlSanitizer _sanitizer;
        private readonly ImageService _imageHandler;
        private readonly ILogger<SyncService> _log;

        public SyncService(UserService userService, SyndicatorContext context, HtmlSanitizer sanitizer, ILogger<SyncService> log, ImageService imageHandler)
        {
            _userService = userService;
            _context = context;
            _sanitizer = sanitizer;
            _log = log;
            _imageHandler = imageHandler;
        }

        public async Task<SyncStatus> SyncFeed(Feed feed, SyncOptions? options = null)
        {
            _log.LogInformation("Syncing feed ({id}) \"{name}\": {url}", feed.FeedId, feed.Name, feed.URL);

            if (feed.URL is null) return new SyncStatus(feed.FeedId, feed.Name, "Missing URL in feed");

            var userId = await _userService.GetUserId();
            if (userId is null) return new SyncStatus(feed.FeedId, feed.Name, "Could not identify user");

            try
            {
                var items = await ReadFeed(feed.FeedId, feed.URL, userId.Value, feed.Icon, options);
                var count = await SaveItems(feed, items);

                _log.LogInformation("Added {count} items for feed {id}", count, feed.FeedId);

                return new SyncStatus(feed.FeedId, feed.Name, count);
            }
            catch (Exception e)
            {
                _log.LogError(e, "An error occurred adding the items");

                await _context.AddAsync(new DBSyncStatus(feed.FeedId, e.Message));
                await _context.SaveChangesAsync();

                return new SyncStatus(feed.FeedId, feed.Name, e.Message);
            }
        }

        private async Task<int> SaveItems(Feed feed, IEnumerable<Item> items)
        {
            var existing = _userService.Owned(_context.Items).Where(i => i.FeedId == feed.FeedId).Select(i => i.UniqueId).ToHashSet();
            var newItems = items.ExceptBy(existing, i => i.UniqueId).ToArray();

            await _context.AddRangeAsync(newItems);
            await _context.AddAsync(new DBSyncStatus(feed.FeedId, newItems.Length));
            await _context.SaveChangesAsync();

            return newItems.Length;
        }

        private async Task<IEnumerable<Item>> ReadFeed(int feedId, string feedUrl, int userId, string? feedIcon, SyncOptions? options)
        {
            using var reader = XmlReader.Create(feedUrl);
            var remoteFeed = SyndicationFeed.Load(reader);

            if (feedIcon is null || options?.RefreshImage == true)
            {
                await UpdateFeedIcon(feedId, remoteFeed);
            }

            return remoteFeed.Items.Select(i => MapItem(feedId, i, userId));
        }

        private Item MapItem(int feedId, SyndicationItem i, int userId)
        {
            return new Item
            {
                FeedId = feedId,
                UserId = userId,
                Unread = true,
                Title = i.Title.Text,
                Author = GetAuthor(i.Authors),
                Content = ReadContent(i.Content ?? i.Summary),
                Datetime = i.PublishDate.UtcDateTime,
                UpdateTime = i.LastUpdatedTime.UtcDateTime,
                Link = GetLink(i.Links),
                UniqueId = GetId(i)
            };
        }

        private static string GetId(SyndicationItem item)
        {
            if (!string.IsNullOrWhiteSpace(item.Id)) return item.Id;

            var title = item.Title?.Text.ToLowerInvariant() ?? "";
            var url = item.Links.FirstOrDefault()?.Uri.ToString() ?? "";

            string key;
            if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(url))
            {
                var sb = new StringBuilder();
                var writer = XmlWriter.Create(sb);
                item.SaveAsRss20(writer);

                key = sb.ToString();
            }
            else
            {
                key = $"{title}-{url}";
            }

            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
            var hashString = hash.Aggregate(new StringBuilder(), (p, c) => p.Append(c.ToString("x2")));
            return hashString.ToString();
        }

        private static string? GetLink(IEnumerable<SyndicationLink> links) => links.FirstOrDefault()?.Uri.ToString();

        private static string? GetAuthor(IEnumerable<SyndicationPerson> authors)
        {
            var author = authors.FirstOrDefault();
            if (author is null) return null;

            if (!string.IsNullOrWhiteSpace(author.Name)) return author.Name;
            if (!string.IsNullOrWhiteSpace(author.Email)) return author.Email;

            return null;
        }

        private string? ReadContent(SyndicationContent? content)
        {
            if (content is null) return null;

            if (content is TextSyndicationContent textContent)
                return _sanitizer.Sanitize(textContent.Text);

            if (content is UrlSyndicationContent urlContent)
                return urlContent.Url.ToString();

            if (content is XmlSyndicationContent)
                return "Unhandled XmlContent";

            return null;
        }

        private async Task UpdateFeedIcon(int feedId, SyndicationFeed feed)
        {
            var updated = await _imageHandler.UpdateIconByUrl(feedId, feed.ImageUrl?.ToString());
            if (!updated) updated = await _imageHandler.UpdateIconByFavicon(feedId, GetLink(feed.Links));
            if (!updated) await _imageHandler.UpdateIconByFavicon(feedId, feed.BaseUri?.ToString());
        }
    }

    public class SyncOptions
    {
        public bool RefreshImage { get; set; }
    }
}