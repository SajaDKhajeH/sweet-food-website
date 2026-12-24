using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orak.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ClothingShop : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Tenants_Vertical",
                schema: "platform",
                table: "Tenants");

            migrationBuilder.DropIndex(
                name: "IX_ShopProductVariants_TenantId_ProductId_SortOrder",
                schema: "shop",
                table: "ShopProductVariants");

            migrationBuilder.DropCheckConstraint(
                name: "CK_OrderReturns_Reason",
                schema: "shop",
                table: "OrderReturns");

            migrationBuilder.DropIndex(
                name: "IX_OrderLines_TenantId_OrderId_LineNumber",
                schema: "shop",
                table: "OrderLines");

            migrationBuilder.AddColumn<string>(
                name: "SizeName",
                schema: "shop",
                table: "ShopProductVariants",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AskedMeasures",
                schema: "shop",
                table: "ShopProducts",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Fit",
                schema: "shop",
                table: "ShopProducts",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ModelHeightCm",
                schema: "shop",
                table: "ShopProducts",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ModelSize",
                schema: "shop",
                table: "ShopProducts",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PreparationDays",
                schema: "shop",
                table: "ShopProducts",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Sheerness",
                schema: "shop",
                table: "ShopProducts",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SizeChartId",
                schema: "shop",
                table: "ShopProducts",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Stretch",
                schema: "shop",
                table: "ShopProducts",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Measures",
                schema: "shop",
                table: "OrderLines",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SizeName",
                schema: "shop",
                table: "OrderLines",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ShopProductMatches",
                schema: "shop",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MatchedProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ShopProductMatches", x => x.Id);
                    table.CheckConstraint("CK_ShopProductMatches_Other", "[MatchedProductId] <> [ProductId]");
                    table.ForeignKey(
                        name: "FK_ShopProductMatches_ShopProducts_TenantId_MatchedProductId",
                        columns: x => new { x.TenantId, x.MatchedProductId },
                        principalSchema: "shop",
                        principalTable: "ShopProducts",
                        principalColumns: new[] { "TenantId", "Id" });
                    table.ForeignKey(
                        name: "FK_ShopProductMatches_ShopProducts_TenantId_ProductId",
                        columns: x => new { x.TenantId, x.ProductId },
                        principalSchema: "shop",
                        principalTable: "ShopProducts",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SizeCharts",
                schema: "shop",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowsJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SizeCharts", x => x.Id);
                    table.UniqueConstraint("AK_SizeCharts_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.CheckConstraint("CK_SizeCharts_Kind", "[Kind] IN (1, 2)");
                    table.CheckConstraint("CK_SizeCharts_RowsJson", "ISJSON([RowsJson]) = 1");
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Tenants_Vertical",
                schema: "platform",
                table: "Tenants",
                sql: "[Vertical] IN (1, 2, 3, 4, 5, 6)");

            migrationBuilder.CreateIndex(
                name: "IX_ShopProductVariants_TenantId_ProductId_SortOrder",
                schema: "shop",
                table: "ShopProductVariants",
                columns: new[] { "TenantId", "ProductId", "SortOrder" })
                .Annotation("SqlServer:Include", new[] { "IsActive", "StockQuantity", "ColorName", "ColorHex", "SizeName" });

            migrationBuilder.CreateIndex(
                name: "IX_ShopProducts_TenantId_SizeChartId",
                schema: "shop",
                table: "ShopProducts",
                columns: new[] { "TenantId", "SizeChartId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_ShopProducts_AskedMeasures",
                schema: "shop",
                table: "ShopProducts",
                sql: "[AskedMeasures] BETWEEN 0 AND 255");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ShopProducts_Fit",
                schema: "shop",
                table: "ShopProducts",
                sql: "[Fit] IN (1, 2, 3, 4)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ShopProducts_Sheerness",
                schema: "shop",
                table: "ShopProducts",
                sql: "[Sheerness] IN (1, 2, 3)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ShopProducts_Stretch",
                schema: "shop",
                table: "ShopProducts",
                sql: "[Stretch] IN (1, 2, 3)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_OrderReturns_Reason",
                schema: "shop",
                table: "OrderReturns",
                sql: "[Reason] BETWEEN 1 AND 6");

            migrationBuilder.CreateIndex(
                name: "IX_OrderLines_TenantId_OrderId_LineNumber",
                schema: "shop",
                table: "OrderLines",
                columns: new[] { "TenantId", "OrderId", "LineNumber" })
                .Annotation("SqlServer:Include", new[] { "ProductId", "VariantId", "ProductName", "ColorName", "SizeName", "SaleUnit", "Quantity", "LineTotalRial", "OrderDiscountRial" });

            migrationBuilder.CreateIndex(
                name: "IX_ShopProductMatches_TenantId_MatchedProductId",
                schema: "shop",
                table: "ShopProductMatches",
                columns: new[] { "TenantId", "MatchedProductId" });

            migrationBuilder.CreateIndex(
                name: "IX_ShopProductMatches_TenantId_ProductId_SortOrder",
                schema: "shop",
                table: "ShopProductMatches",
                columns: new[] { "TenantId", "ProductId", "SortOrder" })
                .Annotation("SqlServer:Include", new[] { "MatchedProductId" });

            migrationBuilder.CreateIndex(
                name: "IX_SizeCharts_TenantId_Name",
                schema: "shop",
                table: "SizeCharts",
                columns: new[] { "TenantId", "Name" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_ShopProducts_SizeCharts_TenantId_SizeChartId",
                schema: "shop",
                table: "ShopProducts",
                columns: new[] { "TenantId", "SizeChartId" },
                principalSchema: "shop",
                principalTable: "SizeCharts",
                principalColumns: new[] { "TenantId", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ShopProducts_SizeCharts_TenantId_SizeChartId",
                schema: "shop",
                table: "ShopProducts");

            migrationBuilder.DropTable(
                name: "ShopProductMatches",
                schema: "shop");

            migrationBuilder.DropTable(
                name: "SizeCharts",
                schema: "shop");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Tenants_Vertical",
                schema: "platform",
                table: "Tenants");

            migrationBuilder.DropIndex(
                name: "IX_ShopProductVariants_TenantId_ProductId_SortOrder",
                schema: "shop",
                table: "ShopProductVariants");

            migrationBuilder.DropIndex(
                name: "IX_ShopProducts_TenantId_SizeChartId",
                schema: "shop",
                table: "ShopProducts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ShopProducts_AskedMeasures",
                schema: "shop",
                table: "ShopProducts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ShopProducts_Fit",
                schema: "shop",
                table: "ShopProducts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ShopProducts_Sheerness",
                schema: "shop",
                table: "ShopProducts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ShopProducts_Stretch",
                schema: "shop",
                table: "ShopProducts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_OrderReturns_Reason",
                schema: "shop",
                table: "OrderReturns");

            migrationBuilder.DropIndex(
                name: "IX_OrderLines_TenantId_OrderId_LineNumber",
                schema: "shop",
                table: "OrderLines");

            migrationBuilder.DropColumn(
                name: "SizeName",
                schema: "shop",
                table: "ShopProductVariants");

            migrationBuilder.DropColumn(
                name: "AskedMeasures",
                schema: "shop",
                table: "ShopProducts");

            migrationBuilder.DropColumn(
                name: "Fit",
                schema: "shop",
                table: "ShopProducts");

            migrationBuilder.DropColumn(
                name: "ModelHeightCm",
                schema: "shop",
                table: "ShopProducts");

            migrationBuilder.DropColumn(
                name: "ModelSize",
                schema: "shop",
                table: "ShopProducts");

            migrationBuilder.DropColumn(
                name: "PreparationDays",
                schema: "shop",
                table: "ShopProducts");

            migrationBuilder.DropColumn(
                name: "Sheerness",
                schema: "shop",
                table: "ShopProducts");

            migrationBuilder.DropColumn(
                name: "SizeChartId",
                schema: "shop",
                table: "ShopProducts");

            migrationBuilder.DropColumn(
                name: "Stretch",
                schema: "shop",
                table: "ShopProducts");

            migrationBuilder.DropColumn(
                name: "Measures",
                schema: "shop",
                table: "OrderLines");

            migrationBuilder.DropColumn(
                name: "SizeName",
                schema: "shop",
                table: "OrderLines");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Tenants_Vertical",
                schema: "platform",
                table: "Tenants",
                sql: "[Vertical] IN (1, 2, 3, 4, 5)");

            migrationBuilder.CreateIndex(
                name: "IX_ShopProductVariants_TenantId_ProductId_SortOrder",
                schema: "shop",
                table: "ShopProductVariants",
                columns: new[] { "TenantId", "ProductId", "SortOrder" })
                .Annotation("SqlServer:Include", new[] { "IsActive", "StockQuantity", "ColorName", "ColorHex" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_OrderReturns_Reason",
                schema: "shop",
                table: "OrderReturns",
                sql: "[Reason] BETWEEN 1 AND 5");

            migrationBuilder.CreateIndex(
                name: "IX_OrderLines_TenantId_OrderId_LineNumber",
                schema: "shop",
                table: "OrderLines",
                columns: new[] { "TenantId", "OrderId", "LineNumber" })
                .Annotation("SqlServer:Include", new[] { "ProductId", "VariantId", "ProductName", "ColorName", "SaleUnit", "Quantity", "LineTotalRial", "OrderDiscountRial" });
        }
    }
}
