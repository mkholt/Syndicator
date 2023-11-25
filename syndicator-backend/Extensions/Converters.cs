using System.Linq.Expressions;
using LinqKit;
using Syndicator.Data.Models;

namespace Syndicator.Backend.Extensions
{
    internal static class Converters
    {
        public static Expression<Func<Feed, Models.DTO.Feed>> FeedToDto() => (f) => new()
        {
            Id = f.FeedId,
            Name = f.Name,
            Url = f.URL,
            HasIcon = f.Icon != null,
            ItemCount = f.Items.Count,
            UnreadCount = f.Items.Count(i => i.Unread),
            StarredCount = f.Items.Count(i => i.Starred),
            Tags = f.Tags.Select(t => SimpleTagToDto().Invoke(t)).ToList(),
            Status = f.Status.OrderByDescending(s => s.Id).Select(s => StatusToDto().Invoke(s)).FirstOrDefault()
        };

        public static Expression<Func<SyncStatus, Models.DTO.SyncStatus>> StatusToDto() => (s) => new Models.DTO.SyncStatus(s.FeedId, null)
        {
            Error = s.Error,
            FeedId = s.FeedId,
            ItemCount = s.ItemCount,
            Status = s.Status,
            SyncTime = s.SyncTime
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
                    Items = f.Items.Where(pred.Compile()).Select(i => ItemToDto().Invoke(i)).ToList(),
                    Tags = f.Tags.Select(t => SimpleTagToDto().Invoke(t)).ToList()
                };
        }

        public static Expression<Func<Item, Models.DTO.Item>> ItemToDto() => (i) => new()
        {
            ItemId = i.ItemId,
            Author = i.Author,
            Content = i.Content,
            Datetime = i.Datetime,
            Link = i.Link,
            Starred = i.Starred,
            Title = i.Title,
            Unread = i.Unread,
            UpdateTime = i.UpdateTime,
            Feed = new()
            {
                Id = i.Feed.FeedId,
                Name = i.Feed.Name,
                Tags = i.Feed.Tags.Select(t => SimpleTagToDto().Invoke(t)).ToList()
            }
        };

        public static Expression<Func<Tag, Models.DTO.BaseTag>> SimpleTagToDto() => (t) => new()
        {
            Id = t.Id,
            Name = t.Name,
            Color = t.Color,
            ItemCount = t.Feeds.Sum(f => f.Items.Count),
            UnreadCount = t.Feeds.Sum(f => f.Items.Count(i => i.Unread))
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
                        Items = f.Items.Where(pred.Compile()).Select(i => ItemToDto().Invoke(i)).ToList()
                    }).ToList()
                };
        }
    }
}
