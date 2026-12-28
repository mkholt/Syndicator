using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Syndicator.Data.Migrations
{
    /// <inheritdoc />
    public partial class FeedDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AwaitingTitle",
                table: "Feeds",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "RootLink",
                table: "Feeds",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Avoid rebuilding Feeds, which would invalidate the status view and reset trigger.
            migrationBuilder.Sql("ALTER TABLE Feeds DROP COLUMN AwaitingTitle;");
            migrationBuilder.Sql("ALTER TABLE Feeds DROP COLUMN RootLink;");
        }
    }
}
