using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orak.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class GeneralShop : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Tenants_Vertical",
                schema: "platform",
                table: "Tenants");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Tenants_Vertical",
                schema: "platform",
                table: "Tenants",
                sql: "[Vertical] IN (1, 2, 3, 4, 5)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Tenants_Vertical",
                schema: "platform",
                table: "Tenants");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Tenants_Vertical",
                schema: "platform",
                table: "Tenants",
                sql: "[Vertical] IN (1, 2, 3, 4)");
        }
    }
}
