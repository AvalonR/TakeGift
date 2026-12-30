using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TakeGift.Migrations
{
    /// <inheritdoc />
    public partial class AddGiftItemLimitTrigger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TRIGGER "trg_gift_items_max_100"
                BEFORE INSERT ON "gift_items"
                WHEN (SELECT COUNT(*) FROM "gift_items" WHERE "GiftListId" = NEW."GiftListId") >= 100
                BEGIN
                    SELECT RAISE(ABORT, 'A list can hold at most 100 items.');
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DROP TRIGGER IF EXISTS "trg_gift_items_max_100";""");
        }
    }
}
