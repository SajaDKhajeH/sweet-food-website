using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orak.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ShopOrderingSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ENamadCode",
                schema: "shop",
                table: "ShopSettings",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ENamadId",
                schema: "shop",
                table: "ShopSettings",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GatewayCredentialsProtected",
                schema: "shop",
                table: "ShopSettings",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "shop",
                table: "ShopSettings",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.CreateTable(
                name: "ShippingMethods",
                schema: "shop",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PriceRial = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    IsPaidToCarrier = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ShippingMethods", x => x.Id);
                    table.CheckConstraint("CK_ShippingMethods_IsPaidToCarrier", "[IsPaidToCarrier] = 0 OR [PriceRial] = 0");
                    table.CheckConstraint("CK_ShippingMethods_PriceRial", "[PriceRial] >= 0");
                });

            migrationBuilder.CreateIndex(
                name: "IX_ShippingMethods_TenantId_IsActive_SortOrder",
                schema: "shop",
                table: "ShippingMethods",
                columns: new[] { "TenantId", "IsActive", "SortOrder" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ShippingMethods",
                schema: "shop");

            migrationBuilder.DropColumn(
                name: "ENamadCode",
                schema: "shop",
                table: "ShopSettings");

            migrationBuilder.DropColumn(
                name: "ENamadId",
                schema: "shop",
                table: "ShopSettings");

            migrationBuilder.DropColumn(
                name: "GatewayCredentialsProtected",
                schema: "shop",
                table: "ShopSettings");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                schema: "shop",
                table: "ShopSettings");
        }
    }
}
