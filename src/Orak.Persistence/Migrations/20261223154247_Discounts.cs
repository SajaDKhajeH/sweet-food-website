using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orak.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Discounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Orders_TotalRial",
                schema: "shop",
                table: "Orders");

            migrationBuilder.AddColumn<Guid>(
                name: "CartDiscountId",
                schema: "shop",
                table: "Orders",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CartDiscountName",
                schema: "shop",
                table: "Orders",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CodeDiscountId",
                schema: "shop",
                table: "Orders",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DiscountCode",
                schema: "shop",
                table: "Orders",
                type: "varchar(20)",
                unicode: false,
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DiscountRial",
                schema: "shop",
                table: "Orders",
                type: "decimal(18,0)",
                precision: 18,
                scale: 0,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ShippingDiscountRial",
                schema: "shop",
                table: "Orders",
                type: "decimal(18,0)",
                precision: 18,
                scale: 0,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "DiscountId",
                schema: "shop",
                table: "OrderLines",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ListPriceRial",
                schema: "shop",
                table: "OrderLines",
                type: "decimal(18,0)",
                precision: 18,
                scale: 0,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OrderDiscountRial",
                schema: "shop",
                table: "OrderLines",
                type: "decimal(18,0)",
                precision: 18,
                scale: 0,
                nullable: false,
                defaultValue: 0m);

            // Nothing was cheaper than usual before. The new column is not there yet when a script is read as a whole.
            migrationBuilder.Sql("EXEC(N'UPDATE [shop].[OrderLines] SET [ListPriceRial] = [UnitPriceRial]');");

            migrationBuilder.CreateTable(
                name: "Discounts",
                schema: "shop",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ValueKind = table.Column<int>(type: "int", nullable: false),
                    Value = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: true),
                    MaxAmountRial = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: true),
                    MinGoodsRial = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: true),
                    Scope = table.Column<int>(type: "int", nullable: false),
                    SaleUnit = table.Column<int>(type: "int", nullable: true),
                    StartsAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    EndsAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    Code = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: true),
                    MaxUses = table.Column<int>(type: "int", nullable: true),
                    MaxUsesPerBuyer = table.Column<int>(type: "int", nullable: true),
                    IsFirstPurchaseOnly = table.Column<bool>(type: "bit", nullable: false),
                    BuyerMobile = table.Column<string>(type: "nvarchar(11)", maxLength: 11, nullable: true),
                    IncludesDiscounted = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Discounts", x => x.Id);
                    table.UniqueConstraint("AK_Discounts_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.CheckConstraint("CK_Discounts_Code", "([Kind] = 4 AND [Code] IS NOT NULL) OR ([Kind] <> 4 AND [Code] IS NULL)");
                    table.CheckConstraint("CK_Discounts_EndsAt", "[EndsAt] > [StartsAt]");
                    table.CheckConstraint("CK_Discounts_Kind", "[Kind] BETWEEN 1 AND 4");
                    table.CheckConstraint("CK_Discounts_Limits", "[MaxAmountRial] > 0 AND [MinGoodsRial] > 0 AND [MaxUses] > 0 AND [MaxUsesPerBuyer] > 0");
                    table.CheckConstraint("CK_Discounts_SaleUnit", "([Kind] = 2 AND [SaleUnit] IS NOT NULL AND [SaleUnit] IN (1, 2)) OR ([Kind] <> 2 AND [SaleUnit] IS NULL)");
                    table.CheckConstraint("CK_Discounts_Scope", "[Scope] BETWEEN 1 AND 3");
                    table.CheckConstraint("CK_Discounts_Value", "([Kind] = 2 AND [ValueKind] = 1 AND [Value] IS NULL) OR ([Kind] <> 2 AND [ValueKind] = 1 AND [Value] IS NOT NULL AND [Value] > 0 AND [Value] <= 90) OR ([Kind] <> 2 AND [ValueKind] = 2 AND [Value] IS NOT NULL AND [Value] > 0) OR ([Kind] = 4 AND [ValueKind] = 3 AND [Value] IS NULL)");
                });

            migrationBuilder.CreateTable(
                name: "DiscountTargets",
                schema: "shop",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DiscountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiscountTargets", x => x.Id);
                    table.CheckConstraint("CK_DiscountTargets_One", "([CategoryId] IS NULL AND [ProductId] IS NOT NULL) OR ([CategoryId] IS NOT NULL AND [ProductId] IS NULL)");
                    table.ForeignKey(
                        name: "FK_DiscountTargets_Discounts_TenantId_DiscountId",
                        columns: x => new { x.TenantId, x.DiscountId },
                        principalSchema: "shop",
                        principalTable: "Discounts",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DiscountTargets_ShopCategories_TenantId_CategoryId",
                        columns: x => new { x.TenantId, x.CategoryId },
                        principalSchema: "shop",
                        principalTable: "ShopCategories",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DiscountTargets_ShopProducts_TenantId_ProductId",
                        columns: x => new { x.TenantId, x.ProductId },
                        principalSchema: "shop",
                        principalTable: "ShopProducts",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DiscountTiers",
                schema: "shop",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DiscountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FromQuantity = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                    Percent = table.Column<decimal>(type: "decimal(5,0)", precision: 5, scale: 0, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiscountTiers", x => x.Id);
                    table.CheckConstraint("CK_DiscountTiers_FromQuantity", "[FromQuantity] > 0");
                    table.CheckConstraint("CK_DiscountTiers_Percent", "[Percent] > 0 AND [Percent] <= 90");
                    table.ForeignKey(
                        name: "FK_DiscountTiers_Discounts_TenantId_DiscountId",
                        columns: x => new { x.TenantId, x.DiscountId },
                        principalSchema: "shop",
                        principalTable: "Discounts",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Orders_TenantId_CartDiscountId",
                schema: "shop",
                table: "Orders",
                columns: new[] { "TenantId", "CartDiscountId" },
                filter: "[CartDiscountId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_TenantId_CodeDiscountId",
                schema: "shop",
                table: "Orders",
                columns: new[] { "TenantId", "CodeDiscountId" },
                filter: "[CodeDiscountId] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Orders_DiscountRial",
                schema: "shop",
                table: "Orders",
                sql: "[DiscountRial] >= 0 AND [DiscountRial] <= [ItemsTotalRial] AND [ShippingDiscountRial] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Orders_TotalRial",
                schema: "shop",
                table: "Orders",
                sql: "[TotalRial] = [ItemsTotalRial] - [DiscountRial] + [ShippingPriceRial]");

            migrationBuilder.CreateIndex(
                name: "IX_OrderLines_TenantId_DiscountId",
                schema: "shop",
                table: "OrderLines",
                columns: new[] { "TenantId", "DiscountId" },
                filter: "[DiscountId] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_OrderLines_ListPriceRial",
                schema: "shop",
                table: "OrderLines",
                sql: "[ListPriceRial] >= [UnitPriceRial]");

            migrationBuilder.AddCheckConstraint(
                name: "CK_OrderLines_OrderDiscountRial",
                schema: "shop",
                table: "OrderLines",
                sql: "[OrderDiscountRial] >= 0 AND [OrderDiscountRial] <= [LineTotalRial]");

            migrationBuilder.CreateIndex(
                name: "IX_Discounts_TenantId_Code",
                schema: "shop",
                table: "Discounts",
                columns: new[] { "TenantId", "Code" },
                unique: true,
                filter: "[Code] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Discounts_TenantId_Kind_IsActive_EndsAt",
                schema: "shop",
                table: "Discounts",
                columns: new[] { "TenantId", "Kind", "IsActive", "EndsAt" });

            migrationBuilder.CreateIndex(
                name: "IX_DiscountTargets_TenantId_CategoryId",
                schema: "shop",
                table: "DiscountTargets",
                columns: new[] { "TenantId", "CategoryId" });

            migrationBuilder.CreateIndex(
                name: "IX_DiscountTargets_TenantId_DiscountId",
                schema: "shop",
                table: "DiscountTargets",
                columns: new[] { "TenantId", "DiscountId" });

            migrationBuilder.CreateIndex(
                name: "IX_DiscountTargets_TenantId_ProductId",
                schema: "shop",
                table: "DiscountTargets",
                columns: new[] { "TenantId", "ProductId" });

            migrationBuilder.CreateIndex(
                name: "IX_DiscountTiers_TenantId_DiscountId_FromQuantity",
                schema: "shop",
                table: "DiscountTiers",
                columns: new[] { "TenantId", "DiscountId", "FromQuantity" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_OrderLines_Discounts_TenantId_DiscountId",
                schema: "shop",
                table: "OrderLines",
                columns: new[] { "TenantId", "DiscountId" },
                principalSchema: "shop",
                principalTable: "Discounts",
                principalColumns: new[] { "TenantId", "Id" });

            migrationBuilder.AddForeignKey(
                name: "FK_Orders_Discounts_TenantId_CartDiscountId",
                schema: "shop",
                table: "Orders",
                columns: new[] { "TenantId", "CartDiscountId" },
                principalSchema: "shop",
                principalTable: "Discounts",
                principalColumns: new[] { "TenantId", "Id" });

            migrationBuilder.AddForeignKey(
                name: "FK_Orders_Discounts_TenantId_CodeDiscountId",
                schema: "shop",
                table: "Orders",
                columns: new[] { "TenantId", "CodeDiscountId" },
                principalSchema: "shop",
                principalTable: "Discounts",
                principalColumns: new[] { "TenantId", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OrderLines_Discounts_TenantId_DiscountId",
                schema: "shop",
                table: "OrderLines");

            migrationBuilder.DropForeignKey(
                name: "FK_Orders_Discounts_TenantId_CartDiscountId",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropForeignKey(
                name: "FK_Orders_Discounts_TenantId_CodeDiscountId",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropTable(
                name: "DiscountTargets",
                schema: "shop");

            migrationBuilder.DropTable(
                name: "DiscountTiers",
                schema: "shop");

            migrationBuilder.DropTable(
                name: "Discounts",
                schema: "shop");

            migrationBuilder.DropIndex(
                name: "IX_Orders_TenantId_CartDiscountId",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Orders_TenantId_CodeDiscountId",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Orders_DiscountRial",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Orders_TotalRial",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_OrderLines_TenantId_DiscountId",
                schema: "shop",
                table: "OrderLines");

            migrationBuilder.DropCheckConstraint(
                name: "CK_OrderLines_ListPriceRial",
                schema: "shop",
                table: "OrderLines");

            migrationBuilder.DropCheckConstraint(
                name: "CK_OrderLines_OrderDiscountRial",
                schema: "shop",
                table: "OrderLines");

            migrationBuilder.DropColumn(
                name: "CartDiscountId",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "CartDiscountName",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "CodeDiscountId",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "DiscountCode",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "DiscountRial",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "ShippingDiscountRial",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "DiscountId",
                schema: "shop",
                table: "OrderLines");

            migrationBuilder.DropColumn(
                name: "ListPriceRial",
                schema: "shop",
                table: "OrderLines");

            migrationBuilder.DropColumn(
                name: "OrderDiscountRial",
                schema: "shop",
                table: "OrderLines");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Orders_TotalRial",
                schema: "shop",
                table: "Orders",
                sql: "[TotalRial] = [ItemsTotalRial] + [ShippingPriceRial]");
        }
    }
}
