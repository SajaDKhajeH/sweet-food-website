using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orak.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ShopDomainProof : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ENamadProof",
                schema: "shop",
                table: "ShopSettings",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ENamadProof",
                schema: "shop",
                table: "ShopSettings");
        }
    }
}
