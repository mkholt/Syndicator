using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Syndicator.Data.Migrations
{
    /// <inheritdoc />
    public partial class IncomingWebhooks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "WebhookKeyHash",
                table: "Feeds",
                type: "TEXT",
                nullable: true);
            // A downgrade removes the key. Keep push-only feeds rotatable after a re-upgrade.
            migrationBuilder.Sql("UPDATE Feeds SET WebhookKeyHash = '' WHERE URL = '' AND Disabled = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Avoid an EF table rebuild: FeedStatuses and ResetSubscription depend on Feeds.
            migrationBuilder.Sql("UPDATE Feeds SET Disabled = 1 WHERE WebhookKeyHash IS NOT NULL");
            migrationBuilder.Sql("ALTER TABLE Feeds DROP COLUMN WebhookKeyHash");
        }
    }
}
