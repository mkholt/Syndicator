using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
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

        private readonly string? _connectionString;
        private readonly QueryLogger _queryLogger;

        public SyndicatorContext(DbContextOptions<SyndicatorContext> options,
            IGetClaimsProvider userData,
            IWebHostEnvironment environment,
            IConfiguration configuration,
            QueryLogger queryLogger
        ) : base(options)
        {
            UserId = userData.UserId;

            _connectionString = environment.IsDevelopment()
                ? configuration.GetConnectionString("AZURE_SQL_CONNECTIONSTRING")
                : Environment.GetEnvironmentVariable("AZURE_SQL_CONNECTIONSTRING");

            _queryLogger = queryLogger;
        }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            optionsBuilder.UseSqlServer(_connectionString, opt => opt.EnableRetryOnFailure());
            optionsBuilder.LogTo(_queryLogger.LogQuery, new[]
            {
                DbLoggerCategory.Database.Command.Name
            }, Microsoft.Extensions.Logging.LogLevel.Information);
        }

        //I only have to override these two version of SaveChanges, as the other two versions call these
        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            if (UserId is null) throw new NullReferenceException("UserID not set when trying to update database");

            this.MarkCreatedItemAsOwnedBy(UserId);
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = new CancellationToken())
        {
            if (UserId is null) throw new NullReferenceException("UserID not set when trying to update database");

            this.MarkCreatedItemAsOwnedBy(UserId);
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Feed>().HasQueryFilter(x => x.OwnedBy == UserId);
            modelBuilder.Entity<FeedStatus>().ToView(nameof(FeedStatuses)).HasQueryFilter(x => x.OwnedBy == UserId).HasKey(x => x.FeedId);
            modelBuilder.Entity<Item>().HasQueryFilter(x => x.OwnedBy == UserId);
            modelBuilder.Entity<Tag>().HasQueryFilter(x => x.OwnedBy == UserId);
            modelBuilder.Entity<SyncStatus>().HasQueryFilter(x => x.Feed != null && x.Feed.OwnedBy == UserId);
        }
    }
}
