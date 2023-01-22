using System.Linq.Expressions;
using LinqKit;
using Syndicator.Models.DB;

namespace Syndicator.Backend.Extensions
{
    internal static class Converters
    {
        public static Expression<Func<Feed, Syndicator.Models.DTO.Feed>> FeedToDto(bool includeItems) => (f) => new()
        {
            Id = f.FeedId,
            Name = f.Name,
            Url = f.URL,
            ItemCount = f.Items.Count,
            Items = includeItems ? f.Items.Select(i => ItemToDto().Invoke(i)).ToList() : new(),
            Tags = f.Tags.Select(t => t.Name).ToList()
        };

        public static Expression<Func<Item, Syndicator.Models.DTO.Item>> ItemToDto() => (i) => new()
        {
            ItemId = i.ItemId,
            Author = i.Author,
            Content = i.Content,
            Datetime = i.Datetime,
            Icon = i.Icon,
            Link = i.Link,
            Starred = i.Starred,
            Thumbnail = i.Thumbnail,
            Title = i.Title,
            Unread = i.Unread,
            UpdateTime = i.UpdateTime
        };

        public static Expression<Func<Tag, Syndicator.Models.DTO.Tag>> TagToDto() => (t) => new()
        {
            Id = t.Id,
            Name = t.Name,
            Color = t.Color,
            Feeds = t.Feeds.Select(f => FeedToDto(false).Invoke(f)).ToList()
        };
    }
}
