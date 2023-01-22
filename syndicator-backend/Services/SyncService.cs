using System.ServiceModel.Syndication;
using Syndicator.Models.DTO;
using System.Xml;
using Syndicator.Backend.Services;
using Syndicator.Backend;
using System.Text;
using System.Security.Cryptography;
using LinqKit;

namespace Syndicator.Functions.Sync
{
    internal class SyncService : ISyncService
    {
        private readonly UserService _userService;
        private readonly SyndicatorContext _context;
        private readonly ILogger<SyncService> _log;

        public SyncService(UserService userService, SyndicatorContext context, ILogger<SyncService> log)
        {
            _userService = userService;
            _context = context;
            _log = log;
        }

        public async Task<SyncStatus> SyncFeed(Feed feed)
        {
            _log.LogInformation("Syncing feed ({id}) \"{name}\": {url}", feed.Id, feed.Name, feed.Url);

            if (feed.Url is null) return new SyncStatus(feed.Id, feed.Name, "Missing URL in feed");

            var userId = await _userService.GetUserId();
            if (userId is null) return new SyncStatus(feed.Id, feed.Name, "Could not identify user");

            try
            {
                var items = ReadFeed(feed.Id, feed.Url, userId.Value);
                var count = await SaveItems(feed, items);

                _log.LogInformation("Added {count} items for feed {id}", count, feed.Id);
                return new SyncStatus(feed.Id, feed.Name, count);
            }
            catch (Exception e)
            {
                _log.LogError(e, "An error occurred adding the items");

                await _context.AddAsync(new Models.DB.SyncStatus(feed.Id, e.Message));
                await _context.SaveChangesAsync();

                return new SyncStatus(feed.Id, feed.Name, e.Message);
            }
        }

        private async Task<int> SaveItems(Feed feed, IEnumerable<Models.DB.Item> items)
        {
            var existing = _userService.Owned(_context.Items).Where(i => i.FeedId == feed.Id).Select(i => i.UniqueId).ToHashSet();
            var newItems = items.ExceptBy(existing, i => i.UniqueId).ToArray();

            await _context.AddRangeAsync(newItems);
            await _context.AddAsync(new Models.DB.SyncStatus(feed.Id, newItems.Length));
            await _context.SaveChangesAsync();

            return newItems.Length;
        }

        private static IEnumerable<Models.DB.Item> ReadFeed(int feedId, string feedUrl, int userId)
        {
            using var reader = XmlReader.Create(feedUrl);
            var remote = SyndicationFeed.Load(reader);
            return remote.Items.Select(i => MapItem(feedId, i, userId));
        }

        private static Models.DB.Item MapItem(int feedId, SyndicationItem i, int userId)
        {
            return new Models.DB.Item
            {
                FeedId = feedId,
                UserId = userId,
                Title = i.Title.Text,
                Author = string.Join(", ", i.Authors?.Select(a => a.Name) ?? Enumerable.Empty<string>()),
                Content = ReadContent(i.Content),
                Datetime = i.PublishDate.UtcDateTime,
                UpdateTime = i.LastUpdatedTime.UtcDateTime,
                Link = i.Links.FirstOrDefault()?.Uri.ToString() ?? "",
                Icon = "",
                Thumbnail = "",
                Unread = true,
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
            } else
            {
                key = $"{title}-{url}";
            }

            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
            var builder = new StringBuilder();
            hash.ForEach(i => builder.Append(i.ToString("x2")));

            return builder.ToString();
        }

        private static string ReadContent(SyndicationContent content)
        {
            if (content is TextSyndicationContent textContent)
                return Sanitize(textContent.Text);

            if (content is UrlSyndicationContent urlContent)
                return urlContent.Url.ToString();

            if (content is XmlSyndicationContent)
                return "Unhandled XmlContent";

            return string.Empty;
        }

        private static string Sanitize(string content) { return content; }
    }
}