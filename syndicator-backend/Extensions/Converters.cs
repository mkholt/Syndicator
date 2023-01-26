using System.Linq.Expressions;
using LinqKit;
using Syndicator.Data.Models;

namespace Syndicator.Backend.Extensions
{
    internal static class Converters
    {
        public static Expression<Func<Feed, Models.DTO.Feed>> FeedToDto(bool includeItems) => (f) => new()
        {
            Id = f.FeedId,
            Name = f.Name,
            Url = f.URL,
            Icon = f.Icon,
            ItemCount = f.Items.Count,
            UnreadCount = f.Items.Count(i => i.Unread),
            Items = includeItems ? f.Items.Select(i => ItemToDto().Invoke(i)).ToList() : new(),
            Tags = f.Tags.Select(t => SimpleTagToDto().Invoke(t)).ToList()
        };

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
            UpdateTime = i.UpdateTime
        };

        public static Expression<Func<Tag, Models.DTO.Tag>> TagToDto() => (t) => new()
        {
            Id = t.Id,
            Name = t.Name,
            Color = t.Color,
            Feeds = t.Feeds.Select(f => FeedToDto(false).Invoke(f)).ToList()
        };

        public static Expression<Func<Tag, Models.DTO.Tag>> SimpleTagToDto() => (t) => new()
        {
            Id = t.Id,
            Name = t.Name,
            Color = t.Color
        };
    }
}
