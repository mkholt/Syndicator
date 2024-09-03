using System.Linq.Expressions;
using LinqKit;
using Syndicator.Data.Models;

namespace Syndicator.Backend.Extensions
{
    internal static class Converters
    {
        public static Models.DTO.Feed ToDto(this FeedStatus f, IEnumerable<Item>? items = null) => new()
        {
            Id = f.FeedId,
            Name = f.Name,
            Url = f.URL,
            HasIcon = f.HasIcon,
            ItemCount = f.ItemCount,
            StarredCount = f.Starred,
            UnreadCount = f.Unread,
            Tags = f.Tags?.Split(",").ToList() ?? [],
            Status = f.SyncStatus != null ? new Models.DTO.SyncStatus(f.FeedId, f.Name)
            {
                Error = f.SyncError,
                ItemCount = f.SyncItemCount,
                Status = f.SyncStatus.Value,
                SyncTime = f.SyncTime ?? DateTime.MinValue
            } : null,
            Items = items?.Select(i => i.ToDto()).ToList() ?? []
        };

        public static Expression<Func<Feed, Models.DTO.Feed>> FeedToDtoWithItems(ExpressionStarter<Item> itemSelector)
        {
            var pred = itemSelector.ToExpression();

            return (f) => new()
            {
                Id = f.FeedId,
                Name = f.Name,
                Url = f.URL,
                ItemCount = f.Items.Count,
                UnreadCount = f.Items.Count(i => i.Unread),
                StarredCount = f.Items.Count(i => i.Starred),
                Items = f.Items.Where(pred.Compile()).OrderBy(i => i.Datetime).Select(i => ItemToDto().Invoke(i)).ToList(),
                Tags = f.Tags.Select(t => t.Name).ToList()
            };
        }

        private static Expression<Func<SyncStatus, Models.DTO.SyncStatus>> StatusToDto() => (s) => new(s.FeedId, null)
        {
            Error = s.Error,
            FeedId = s.FeedId,
            ItemCount = s.ItemCount,
            Status = s.Status,
            SyncTime = s.SyncTime
        };

        public static Expression<Func<Item, Models.DTO.Item>> ItemToDto() => (i) => new()
        {
            ItemId = i.ItemId,
            FeedId = i.FeedId,
            Author = i.Author,
            Content = i.Content,
            Datetime = i.Datetime,
            Link = i.Link,
            Starred = i.Starred,
            Title = i.Title,
            Unread = i.Unread,
            UpdateTime = i.UpdateTime
        };

        public static Models.DTO.Item ToDto(this Item item) => new()
        {
            ItemId = item.ItemId,
            FeedId = item.FeedId,
            Author = item.Author,
            Content = item.Content,
            Datetime = item.Datetime,
            Link = item.Link,
            Starred = item.Starred,
            Title = item.Title,
            Unread = item.Unread,
            UpdateTime = item.UpdateTime
        };

        public static Expression<Func<Tag, Models.DTO.BaseTag>> SimpleTagToDto() => (t) => new()
        {
            Id = t.Id,
            Name = t.Name,
            Color = t.Color
        };

        public static Expression<Func<Tag, Models.DTO.Tag>> TagToDto() => (t) => new()
        {
            Id = t.Id,
            Name = t.Name,
            Color = t.Color,
            Feeds = t.Feeds.Select(f => new Models.DTO.TagFeed
            {
                Id = f.FeedId,
                Name = f.Name
            }).ToList()
        };

        public static Expression<Func<Tag, Models.DTO.Tag>> TagToDtoWithItems(ExpressionStarter<Item> itemSelector)
        {
            var pred = itemSelector.ToExpression();

            return (t) => new()
                {
                    Id = t.Id,
                    Name = t.Name,
                    Color = t.Color,
                    Feeds = t.Feeds.Select(f => new Models.DTO.TagFeed
                    {
                        Id = f.FeedId,
                        Name = f.Name,
                        Items = f.Items.Where(pred.Compile()).OrderBy(i => i.Datetime).Select(i => ItemToDto().Invoke(i)).ToList()
                    }).ToList()
                };
        }
    }
}
