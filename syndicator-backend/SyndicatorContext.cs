using Microsoft.EntityFrameworkCore;
using Syndicator.Models.DB;

namespace Syndicator.Backend
{
    public class SyndicatorContext : DbContext
    {
        public DbSet<User> Users { get; set; }

        public DbSet<Feed> Feeds { get; set; }

        public DbSet<Item> Items { get; set; }

        public DbSet<Tag> Tags { get; set; }

        public DbSet<SyncStatus> SyncStatuses { get; set; }

        public string DbPath { get; }

        public SyndicatorContext()
        {
            var folder = Environment.SpecialFolder.LocalApplicationData;
            var path = Environment.GetFolderPath(folder);
            DbPath = Path.Join(path, "syndicator.db");
        }

        // The following configures EF to create a Sqlite database file in the
        // special "local" folder for your platform.
        protected override void OnConfiguring(DbContextOptionsBuilder options)
            => options.UseSqlite($"Data Source={DbPath}");
    }
}
