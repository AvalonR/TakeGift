using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TakeGift.Migrations
{
    /// <inheritdoc />
    public partial class AddGiftItemKind : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Kind",
                table: "gift_items",
                type: "TEXT",
                maxLength: 16,
                nullable: false,
                defaultValue: "Concrete");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Kind",
                table: "gift_items");
        }
    }
}
