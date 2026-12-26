using System.Text.Json;
using ArticleMetadata = Syndicator.Models.DTO.ArticleMetadata;
using Microsoft.EntityFrameworkCore;
using Syndicator.Data.Auth;
using Syndicator.Data.Models;

namespace Syndicator.Data
{
    public sealed class SyndicatorContext : DbContext
    {
        public DbSet<Account> Accounts => Set<Account>();
        public DbSet<ExternalIdentity> ExternalIdentities => Set<ExternalIdentity>();
        public DbSet<Invitation> Invitations => Set<Invitation>();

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

        // Sign-in can run before a reader principal exists. Never allow reader writes here.
        public Task<int> SaveAccountsAsync()
        {
            if (ChangeTracker.Entries().Any(e => e.State is not EntityState.Unchanged
                && e.Entity is not (Account or ExternalIdentity or Invitation)))
                throw new InvalidOperationException("Expected only account changes");
            return base.SaveChangesAsync(true);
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
            modelBuilder.Entity<ExternalIdentity>().HasIndex(x => new { x.Issuer, x.Subject }).IsUnique();
            modelBuilder.Entity<Account>().Property(x => x.Status).HasConversion<string>();
            // Publisher metadata is an immutable snapshot, replaced as a unit on refresh.
            modelBuilder.Entity<Item>().Property(x => x.Metadata).HasConversion(
                value => JsonSerializer.Serialize(value, JsonSerializerOptions.Default),
                json => JsonSerializer.Deserialize<ArticleMetadata>(json, JsonSerializerOptions.Default));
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
