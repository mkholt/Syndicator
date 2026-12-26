using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Syndicator.Data.Migrations
{
    /// <inheritdoc />
    public partial class SqliteInitial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Accounts",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    DisplayName = table.Column<string>(type: "TEXT", nullable: false),
                    Email = table.Column<string>(type: "TEXT", nullable: true),
                    Administrator = table.Column<bool>(type: "INTEGER", nullable: false),
                    Status = table.Column<string>(type: "TEXT", nullable: false),
                    SessionVersion = table.Column<Guid>(type: "TEXT", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    LastLoginUtc = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Accounts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Invitations",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    ExpiresUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Invitations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ExternalIdentities",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Issuer = table.Column<string>(type: "TEXT", nullable: false),
                    Subject = table.Column<string>(type: "TEXT", nullable: false),
                    Provider = table.Column<string>(type: "TEXT", nullable: false),
                    AccountId = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExternalIdentities", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExternalIdentities_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Feeds",
                columns: table => new
                {
                    FeedId = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    OwnedBy = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    URL = table.Column<string>(type: "TEXT", nullable: false),
                    Icon = table.Column<string>(type: "TEXT", nullable: true),
                    ClaimId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Disabled = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    ETag = table.Column<string>(type: "TEXT", nullable: true),
                    Failures = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 0),
                    LastModified = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    LastNewItemUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    LastSuccessUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    LeaseUntilUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    NextCheckUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    RetryAfterUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Unchanged = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 0),
                    ValidatorTarget = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Feeds", x => x.FeedId);
                });

            migrationBuilder.CreateTable(
                name: "Tags",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Color = table.Column<string>(type: "TEXT", maxLength: 9, nullable: false),
                    OwnedBy = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tags", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Items",
                columns: table => new
                {
                    ItemId = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    FeedId = table.Column<int>(type: "INTEGER", nullable: false),
                    UniqueId = table.Column<string>(type: "TEXT", nullable: false),
                    Datetime = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdateTime = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Title = table.Column<string>(type: "TEXT", nullable: false),
                    Content = table.Column<string>(type: "TEXT", nullable: true),
                    Link = table.Column<string>(type: "TEXT", nullable: true),
                    Author = table.Column<string>(type: "TEXT", nullable: true),
                    Unread = table.Column<bool>(type: "INTEGER", nullable: false),
                    Starred = table.Column<bool>(type: "INTEGER", nullable: false),
                    OwnedBy = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Items", x => x.ItemId);
                    table.ForeignKey(
                        name: "FK_Items_Feeds_FeedId",
                        column: x => x.FeedId,
                        principalTable: "Feeds",
                        principalColumn: "FeedId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SyncStatuses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    FeedId = table.Column<int>(type: "INTEGER", nullable: false),
                    SyncTime = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    Status = table.Column<bool>(type: "INTEGER", nullable: false),
                    ItemCount = table.Column<int>(type: "INTEGER", nullable: true),
                    Error = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SyncStatuses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SyncStatuses_Feeds_FeedId",
                        column: x => x.FeedId,
                        principalTable: "Feeds",
                        principalColumn: "FeedId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FeedTag",
                columns: table => new
                {
                    FeedsFeedId = table.Column<int>(type: "INTEGER", nullable: false),
                    TagsId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FeedTag", x => new { x.FeedsFeedId, x.TagsId });
                    table.ForeignKey(
                        name: "FK_FeedTag_Feeds_FeedsFeedId",
                        column: x => x.FeedsFeedId,
                        principalTable: "Feeds",
                        principalColumn: "FeedId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FeedTag_Tags_TagsId",
                        column: x => x.TagsId,
                        principalTable: "Tags",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ExternalIdentities_AccountId",
                table: "ExternalIdentities",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_ExternalIdentities_Issuer_Subject",
                table: "ExternalIdentities",
                columns: new[] { "Issuer", "Subject" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FeedTag_TagsId",
                table: "FeedTag",
                column: "TagsId");

            migrationBuilder.CreateIndex(
                name: "IX_Items_FeedId_UniqueId",
                table: "Items",
                columns: new[] { "FeedId", "UniqueId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Feeds_Disabled_NextCheckUtc",
                table: "Feeds",
                columns: new[] { "Disabled", "NextCheckUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SyncStatuses_FeedId",
                table: "SyncStatuses",
                column: "FeedId");

            // Invalidate even if a refresh committed between reading and editing the URL.
            migrationBuilder.Sql("""
                CREATE TRIGGER ResetSubscription AFTER UPDATE OF URL ON Feeds WHEN NEW.URL <> OLD.URL
                BEGIN
                    UPDATE Feeds SET ValidatorTarget=NULL, ETag=NULL, LastModified=NULL, NextCheckUtc=NULL, RetryAfterUtc=NULL,
                        LastSuccessUtc=NULL, LastNewItemUtc=NULL, Failures=0, Unchanged=0,
                        ClaimId=NULL, LeaseUntilUtc=NULL, Icon=NULL WHERE FeedId=NEW.FeedId;
                END;
                """);

            migrationBuilder.Sql("""
                CREATE VIEW FeedStatuses AS
                SELECT f.FeedId, f.Name, f.URL, f.Icon, f.OwnedBy,
                       (f.Icon IS NOT NULL) AS HasIcon,
                       (SELECT COUNT(*) FROM Items i WHERE i.FeedId=f.FeedId AND i.OwnedBy=f.OwnedBy) AS ItemCount,
                       (SELECT COUNT(*) FROM Items i WHERE i.FeedId=f.FeedId AND i.OwnedBy=f.OwnedBy AND i.Starred=1) AS Starred,
                       (SELECT COUNT(*) FROM Items i WHERE i.FeedId=f.FeedId AND i.OwnedBy=f.OwnedBy AND i.Unread=1) AS Unread,
                       s.Status AS SyncStatus, s.SyncTime, s.Error AS SyncError, s.ItemCount AS SyncItemCount,
                       (SELECT group_concat(t.Name, ', ') FROM FeedTag ft JOIN Tags t ON t.Id=ft.TagsId
                        WHERE ft.FeedsFeedId=f.FeedId AND t.OwnedBy=f.OwnedBy) AS Tags
                FROM Feeds f
                LEFT JOIN SyncStatuses s ON s.Id=(
                    SELECT Id FROM SyncStatuses WHERE FeedId=f.FeedId ORDER BY julianday(SyncTime) DESC, Id DESC LIMIT 1)
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER ResetSubscription");
            migrationBuilder.Sql("DROP VIEW FeedStatuses");
            migrationBuilder.DropTable(
                name: "ExternalIdentities");

            migrationBuilder.DropTable(
                name: "Invitations");

            migrationBuilder.DropTable(
                name: "Accounts");

            migrationBuilder.DropTable(
                name: "FeedTag");

            migrationBuilder.DropTable(
                name: "Items");

            migrationBuilder.DropTable(
                name: "SyncStatuses");

            migrationBuilder.DropTable(
                name: "Tags");

            migrationBuilder.DropTable(
                name: "Feeds");
        }
    }
}
