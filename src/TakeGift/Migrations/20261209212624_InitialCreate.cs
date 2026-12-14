using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TakeGift.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "gift_lists",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    PublicToken = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    ManageToken = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Title = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    Occasion = table.Column<string>(type: "TEXT", maxLength: 80, nullable: true),
                    OccasionDate = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    Note = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    OwnerName = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    ClosedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_gift_lists", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "gift_items",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    GiftListId = table.Column<int>(type: "INTEGER", nullable: false),
                    Title = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    PriceCents = table.Column<int>(type: "INTEGER", nullable: false),
                    Quantity = table.Column<int>(type: "INTEGER", nullable: false),
                    Priority = table.Column<int>(type: "INTEGER", nullable: false),
                    Url = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    Note = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    Position = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_gift_items", x => x.Id);
                    table.ForeignKey(
                        name: "FK_gift_items_gift_lists_GiftListId",
                        column: x => x.GiftListId,
                        principalTable: "gift_lists",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "claims",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    GiftItemId = table.Column<int>(type: "INTEGER", nullable: false),
                    ClaimerName = table.Column<string>(type: "TEXT", maxLength: 80, nullable: true),
                    NameVisibility = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    ClaimerToken = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    ClaimedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_claims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_claims_gift_items_GiftItemId",
                        column: x => x.GiftItemId,
                        principalTable: "gift_items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_claims_GiftItemId",
                table: "claims",
                column: "GiftItemId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_gift_items_GiftListId",
                table: "gift_items",
                column: "GiftListId");

            migrationBuilder.CreateIndex(
                name: "IX_gift_lists_ManageToken",
                table: "gift_lists",
                column: "ManageToken",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_gift_lists_PublicToken",
                table: "gift_lists",
                column: "PublicToken",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "claims");

            migrationBuilder.DropTable(
                name: "gift_items");

            migrationBuilder.DropTable(
                name: "gift_lists");
        }
    }
}
