using Microsoft.EntityFrameworkCore;

namespace Syndicator.Data.Auth
{
    /// <summary>
    /// Modified from https://www.thereformedprogrammer.net/part-2-handling-data-authorization-asp-net-core-and-entity-framework-core/
    /// </summary>
    public static class UserOwnedExtensions
    {
        public static void EnforceOwnership(this DbContext context, string userId)
        {
            foreach (var entityEntry in context.ChangeTracker.Entries()
                .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
            {
                if (entityEntry.Entity is IUserOwned entityToMark)
                {
                    if (entityEntry.State == EntityState.Added)
                        entityToMark.SetOwnedBy(userId);
                    else if (entityToMark.OwnedBy != userId || entityEntry.Property(nameof(IUserOwned.OwnedBy)).OriginalValue as string != userId)
                        throw new InvalidOperationException("Cannot change another owner's record.");
                }
            }
        }
    }
}
