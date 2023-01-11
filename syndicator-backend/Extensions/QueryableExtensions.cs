using syndicator_backend.Models;

namespace syndicator_backend.Extensions
{
    public static class QueryableExtensions
    {
        public static IQueryable<Item> Filter(this IQueryable<Item> query, DTO.ItemFilter? filter) =>
            filter switch
            {
                DTO.ItemFilter.Unread => query.Where(f => f.Unread),
                DTO.ItemFilter.Starred => query.Where(f => f.Starred),
                _ => query
            };
    }
}
