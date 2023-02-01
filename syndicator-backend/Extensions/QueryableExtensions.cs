using LinqKit;
using Syndicator.Data.Models;
using System.Linq.Expressions;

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

        public static ExpressionStarter<Item> ToPredicate(this Models.DTO.ItemFilter? filter)
        {
            var pred = PredicateBuilder.New<Item>(true);
            switch (filter)
            {
                case Models.DTO.ItemFilter.Starred:
                    pred.And(i => i.Starred);
                    break;
                case Models.DTO.ItemFilter.Unread:
                    pred.And(i => i.Unread);
                    break;
            }

            return pred;
        }

        public static Expression<Func<T, bool>> ToExpression<T>(this ExpressionStarter<T> expr) => expr;
    }
}
