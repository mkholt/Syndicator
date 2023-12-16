using Microsoft.EntityFrameworkCore;

namespace Syndicator.Data.Auth
{
    /// <summary>
    /// Modified from https://www.thereformedprogrammer.net/part-2-handling-data-authorization-asp-net-core-and-entity-framework-core/
    /// </summary>
    public static class UserOwnedExtensions
    {
        public static void MarkCreatedItemAsOwnedBy(this DbContext context, string userId)
        {
            foreach (var entityEntry in context.ChangeTracker.Entries()
                .Where(e => e.State == EntityState.Added))
            {
                if (entityEntry.Entity is IUserOwned entityToMark)
                {
                    entityToMark.SetOwnedBy(userId);
                }
            }
        }
    }
}
