using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Syndicator.Data.Migrations
{
    /// <inheritdoc />
    public partial class ArticleMetadata : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Metadata",
                table: "Items",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Native SQLite DROP COLUMN keeps the FeedStatuses view valid; EF's
            // table rebuild would leave it referencing a missing Items table.
            migrationBuilder.Sql("ALTER TABLE Items DROP COLUMN Metadata;");
        }
    }
}
