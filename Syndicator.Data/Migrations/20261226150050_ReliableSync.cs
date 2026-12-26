using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Syndicator.Data.Migrations
{
    /// <inheritdoc />
    public partial class ReliableSync : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Do not silently combine articles with different content or ownership.
            migrationBuilder.Sql("""
                CREATE TEMP TABLE Copies AS
                    SELECT FeedId, UniqueId, min(ItemId) AS KeepId, min(Unread) AS Unread, max(Starred) AS Starred
                    FROM Items GROUP BY FeedId, UniqueId HAVING count(*) > 1;
                CREATE TEMP TABLE ReviewItemIdentities (
                    Problems INTEGER CONSTRAINT Review_blank_or_ambiguous_item_IDs CHECK (Problems = 0));
                INSERT INTO ReviewItemIdentities SELECT EXISTS (
                    SELECT 1 FROM Items i JOIN Feeds f USING (FeedId)
                    WHERE trim(i.UniqueId) = '' OR i.OwnedBy <> f.OwnedBy
                       OR i.UniqueId = 'e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855'
                    UNION ALL
                    SELECT 1 FROM Copies c JOIN Items i USING (FeedId, UniqueId) JOIN Items k ON k.ItemId=c.KeepId
                    WHERE (i.Title, i.Content, i.Author, i.Link, i.Datetime, i.UpdateTime)
                       IS NOT (k.Title, k.Content, k.Author, k.Link, k.Datetime, k.UpdateTime));
                DROP TABLE ReviewItemIdentities;
                UPDATE Items SET Unread=c.Unread, Starred=c.Starred FROM Copies c WHERE ItemId=c.KeepId;
                DELETE FROM Items WHERE ItemId IN (
                    SELECT i.ItemId FROM Copies c JOIN Items i USING (FeedId, UniqueId) WHERE i.ItemId <> c.KeepId);
                DROP TABLE Copies;
                """);

            migrationBuilder.DropIndex(
                name: "IX_Items_FeedId",
                table: "Items");

            migrationBuilder.AddColumn<Guid>(
                name: "ClaimId",
                table: "Feeds",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Disabled",
                table: "Feeds",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ETag",
                table: "Feeds",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Failures",
                table: "Feeds",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastModified",
                table: "Feeds",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastNewItemUtc",
                table: "Feeds",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastSuccessUtc",
                table: "Feeds",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LeaseUntilUtc",
                table: "Feeds",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "NextCheckUtc",
                table: "Feeds",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RetryAfterUtc",
                table: "Feeds",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Unchanged",
                table: "Feeds",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "ValidatorTarget",
                table: "Feeds",
                type: "TEXT",
                nullable: true);

            // Invalidate even if a refresh committed between reading and editing the URL.
            migrationBuilder.Sql("""
                CREATE TRIGGER ResetSubscription AFTER UPDATE OF URL ON Feeds WHEN NEW.URL <> OLD.URL
                BEGIN
                    UPDATE Feeds SET ValidatorTarget=NULL, ETag=NULL, LastModified=NULL, NextCheckUtc=NULL, RetryAfterUtc=NULL,
                        LastSuccessUtc=NULL, LastNewItemUtc=NULL, Failures=0, Unchanged=0,
                        ClaimId=NULL, LeaseUntilUtc=NULL, Icon=NULL WHERE FeedId=NEW.FeedId;
                END;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Items_FeedId_UniqueId",
                table: "Items",
                columns: new[] { "FeedId", "UniqueId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Feeds_Disabled_NextCheckUtc",
                table: "Feeds",
                columns: new[] { "Disabled", "NextCheckUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER ResetSubscription");
            migrationBuilder.DropIndex(
                name: "IX_Items_FeedId_UniqueId",
                table: "Items");

            migrationBuilder.DropIndex(
                name: "IX_Feeds_Disabled_NextCheckUtc",
                table: "Feeds");

            // Native DROP COLUMN keeps FeedStatuses intact (avoid an EF table rebuild).
            migrationBuilder.Sql("""
                ALTER TABLE Feeds DROP COLUMN ClaimId;
                ALTER TABLE Feeds DROP COLUMN Disabled;
                ALTER TABLE Feeds DROP COLUMN ETag;
                ALTER TABLE Feeds DROP COLUMN Failures;
                ALTER TABLE Feeds DROP COLUMN LastModified;
                ALTER TABLE Feeds DROP COLUMN LastNewItemUtc;
                ALTER TABLE Feeds DROP COLUMN LastSuccessUtc;
                ALTER TABLE Feeds DROP COLUMN LeaseUntilUtc;
                ALTER TABLE Feeds DROP COLUMN NextCheckUtc;
                ALTER TABLE Feeds DROP COLUMN RetryAfterUtc;
                ALTER TABLE Feeds DROP COLUMN Unchanged;
                ALTER TABLE Feeds DROP COLUMN ValidatorTarget;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Items_FeedId",
                table: "Items",
                column: "FeedId");
        }
    }
}
