using Microsoft.EntityFrameworkCore;
using Syndicator.Data.Auth;
using Syndicator.Data.Models;

namespace Syndicator.Data
{
    public sealed class SyndicatorContext : DbContext
    {
        public DbSet<Feed> Feeds { get; set; }

        public DbSet<Item> Items { get; set; }

        public DbSet<Tag> Tags { get; set; }

        public DbSet<SyncStatus> SyncStatuses { get; set; }

        private static string? _dbPath;
        public static string DbPath => _dbPath ??= Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "syndicator.db");

        private readonly string? _userId;

        public SyndicatorContext(DbContextOptions<SyndicatorContext> options, IGetClaimsProvider userData) : base(options)
        {
            _userId = userData.UserId;
        }

        //I only have to override these two version of SaveChanges, as the other two versions call these
        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            if (_userId is null) throw new NullReferenceException("UserID not set when trying to update database");

            this.MarkCreatedItemAsOwnedBy(_userId);
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = new CancellationToken())
        {
            if (_userId is null) throw new NullReferenceException("UserID not set when trying to update database");

            this.MarkCreatedItemAsOwnedBy(_userId);
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Feed>().HasQueryFilter(x => x.OwnedBy == _userId);
            modelBuilder.Entity<Item>().HasQueryFilter(x => x.OwnedBy == _userId);
            modelBuilder.Entity<Tag>().HasQueryFilter(x => x.OwnedBy == _userId);
            modelBuilder.Entity<SyncStatus>().HasQueryFilter(x => x.Feed.OwnedBy == _userId);
        }
    }
}
