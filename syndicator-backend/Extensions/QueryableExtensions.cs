using syndicator_backend.Models;

namespace syndicator_backend.Extensions
{
    internal static class QueryableExtensions
    {
        public static IQueryable<Item> Filter(this IQueryable<Item> query, Syndicator.Models.DTO.ItemFilter? filter) =>
            filter switch
            {
                Syndicator.Models.DTO.ItemFilter.Unread => query.Where(f => f.Unread),
                Syndicator.Models.DTO.ItemFilter.Starred => query.Where(f => f.Starred),
                _ => query
            };
    }
}
