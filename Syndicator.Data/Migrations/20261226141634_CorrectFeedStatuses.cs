using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Syndicator.Data.Migrations
{
    /// <inheritdoc />
    public partial class CorrectFeedStatuses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER VIEW FeedStatuses AS
                SELECT f.FeedId, f.Name, f.URL, f.Icon, f.OwnedBy,
                       CAST(CASE WHEN f.Icon IS NULL THEN 0 ELSE 1 END AS bit) AS HasIcon,
                       (SELECT COUNT(*) FROM Items i WHERE i.FeedId=f.FeedId AND i.OwnedBy=f.OwnedBy) AS ItemCount,
                       (SELECT COUNT(*) FROM Items i WHERE i.FeedId=f.FeedId AND i.OwnedBy=f.OwnedBy AND i.Starred=1) AS Starred,
                       (SELECT COUNT(*) FROM Items i WHERE i.FeedId=f.FeedId AND i.OwnedBy=f.OwnedBy AND i.Unread=1) AS Unread,
                       s.Status AS SyncStatus, s.SyncTime, s.Error AS SyncError, s.ItemCount AS SyncItemCount,
                       (SELECT STRING_AGG(t.Name, ', ') FROM FeedTag ft JOIN Tags t ON t.Id=ft.TagsId
                        WHERE ft.FeedsFeedId=f.FeedId AND t.OwnedBy=f.OwnedBy) AS Tags
                FROM Feeds f
                LEFT JOIN SyncStatuses s ON s.Id=(
                    SELECT TOP (1) Id FROM SyncStatuses WHERE FeedId=f.FeedId ORDER BY SyncTime DESC, Id DESC)
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP VIEW FeedStatuses");
            new FeedStatusView().UpOperations.ToList().ForEach(migrationBuilder.Operations.Add);
        }
    }
}
