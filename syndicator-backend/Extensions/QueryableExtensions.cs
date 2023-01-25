using Syndicator.Data.Models;

namespace Syndicator.Backend.Extensions
{
    internal static class QueryableExtensions
    {
        public static IQueryable<Item> Filter(this IQueryable<Item> query, Models.DTO.ItemFilter? filter) =>
            filter switch
            {
                Models.DTO.ItemFilter.Unread => query.Where(f => f.Unread),
                Models.DTO.ItemFilter.Starred => query.Where(f => f.Starred),
                _ => query
            };
    }
}
