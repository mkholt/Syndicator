using Microsoft.EntityFrameworkCore;
using Syndicator.Data.Auth;
using Syndicator.Data.Models;

namespace Syndicator.Data
{
    public sealed class SyndicatorContext : DbContext
    {
        public DbSet<Feed> Feeds { get; set; }

        public DbSet<FeedStatus> FeedStatuses { get; set; }

        public DbSet<Item> Items { get; set; }

        public DbSet<Tag> Tags { get; set; }

        public DbSet<SyncStatus> SyncStatuses { get; set; }

        public string? UserId { get; }

        public SyndicatorContext(DbContextOptions<SyndicatorContext> options,
            IGetClaimsProvider userData) : base(options)
        {
            UserId = userData.UserId;
        }

        //I only have to override these two version of SaveChanges, as the other two versions call these
        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            if (UserId is null) throw new NullReferenceException("UserID not set when trying to update database");

            this.EnforceOwnership(UserId);
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = new CancellationToken())
        {
            if (UserId is null) throw new NullReferenceException("UserID not set when trying to update database");

            this.EnforceOwnership(UserId);
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Item>().HasIndex(x => new { x.FeedId, x.UniqueId }).IsUnique();
            modelBuilder.Entity<Feed>().HasIndex(x => new { x.Disabled, x.NextCheckUtc });
            // Include the owner in UPDATE/DELETE predicates, even for detached rows.
            modelBuilder.Entity<Feed>().Property(x => x.OwnedBy).IsConcurrencyToken();
            modelBuilder.Entity<Item>().Property(x => x.OwnedBy).IsConcurrencyToken();
            modelBuilder.Entity<Tag>().Property(x => x.OwnedBy).IsConcurrencyToken();
            modelBuilder.Entity<Feed>().HasQueryFilter(x => x.OwnedBy == UserId);
            modelBuilder.Entity<FeedStatus>().ToView(nameof(FeedStatuses)).HasQueryFilter(x => x.OwnedBy == UserId).HasKey(x => x.FeedId);
            modelBuilder.Entity<Item>().HasQueryFilter(x => x.OwnedBy == UserId);
            modelBuilder.Entity<Tag>().HasQueryFilter(x => x.OwnedBy == UserId);
            modelBuilder.Entity<SyncStatus>().HasQueryFilter(x => x.Feed != null && x.Feed.OwnedBy == UserId);
        }
    }
}
