using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Syndicator.Data.Migrations
{
    /// <inheritdoc />
    public partial class FeedStatusView : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                CREATE VIEW FeedStatuses AS
                    WITH
						FeedTags AS (
						SELECT f.FeedId, STRING_AGG(t.Name, ', ') AS Tags
							FROM dbo.Feeds f
							LEFT JOIN dbo.FeedTag ft ON f.FeedId = ft.FeedsFeedId
							LEFT JOIN dbo.Tags t ON ft.TagsId = t.Id
							GROUP BY f.FeedId
						),
						ItemCounts AS (
							SELECT
								FeedId,
								SUM(CASE WHEN Starred = 0 THEN 1 ELSE 0 END) AS StarredItemCount,
								SUM(CASE WHEN Unread = 0 THEN 1 ELSE 0 END) AS ReadItemCount,
								SUM(CASE WHEN Unread = 1 THEN 1 ELSE 0 END) AS UnreadItemCount,
								COUNT(ItemId) As TotalItemCount
							FROM dbo.Items
							GROUP BY FeedId
						),
						FeedStatuses AS (
							SELECT
								f.FeedId,
								s.Status,
								s.SyncTime,
								s.ItemCount,
								s.Error
							FROM dbo.Feeds f
							JOIN dbo.SyncStatuses s ON f.FeedId = s.FeedId
							WHERE s.SyncTime = (SELECT MAX(SyncTime) FROM dbo.SyncStatuses WHERE FeedId = f.FeedId)
						)

					SELECT 
						f.FeedId,
						f.Name,
						f.URL,
						f.Icon,
						f.OwnedBy,
						CASE WHEN [f].[Icon] IS NOT NULL THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END AS HasIcon,
						COALESCE(ic.TotalItemCount, 0) AS ItemCount,
						COALESCE(ic.StarredItemCount, 0) AS Starred,
						COALESCE(ic.UnreadItemCount, 0) AS Unread,
						fs.Status AS SyncStatus,
						fs.SyncTime AS SyncTime,
						fs.Error AS SyncError,
						fs.ItemCount AS SyncItemCount,
						ft.Tags
					FROM Feeds as f
					LEFT JOIN FeedTags AS ft ON ft.FeedId = f.FeedId
					LEFT JOIN ItemCounts AS ic ON ic.FeedId = f.FeedId
					LEFT JOIN FeedStatuses AS fs ON fs.FeedId = f.feedId
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP VIEW FeedStatuses");
        }
    }
}
