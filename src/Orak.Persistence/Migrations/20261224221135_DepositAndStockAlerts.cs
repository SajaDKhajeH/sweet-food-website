using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orak.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DepositAndStockAlerts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OrderReturns_TenantId_RefundedAt_OrderId",
                schema: "shop",
                table: "OrderReturns");

            migrationBuilder.DropIndex(
                name: "UX_OrderPayments_Paid",
                schema: "shop",
                table: "OrderPayments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_OrderEvents_Kind",
                schema: "shop",
                table: "OrderEvents");

            migrationBuilder.AddColumn<int>(
                name: "DepositPercent",
                schema: "shop",
                table: "ShopSettings",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "OffersStockAlerts",
                schema: "shop",
                table: "ShopSettings",
                type: "bit",
                nullable: false,
                defaultValue: true); // On for the shops there are, as it is for a new one.

            migrationBuilder.AddColumn<decimal>(
                name: "SewingExtraRial",
                schema: "shop",
                table: "ShopProducts",
                type: "decimal(18,0)",
                precision: 18,
                scale: 0,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "KeptRial",
                schema: "shop",
                table: "Orders",
                type: "decimal(18,0)",
                precision: 18,
                scale: 0,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "RestRial",
                schema: "shop",
                table: "Orders",
                type: "decimal(18,0)",
                precision: 18,
                scale: 0,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OffRestRial",
                schema: "shop",
                table: "OrderReturns",
                type: "decimal(18,0)",
                precision: 18,
                scale: 0,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "IsRest",
                schema: "shop",
                table: "OrderPayments",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "StockAlerts",
                schema: "shop",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VariantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Mobile = table.Column<string>(type: "varchar(11)", unicode: false, maxLength: 11, nullable: false),
                    IpHash = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockAlerts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StockAlerts_ShopProductVariants_TenantId_VariantId",
                        columns: x => new { x.TenantId, x.VariantId },
                        principalSchema: "shop",
                        principalTable: "ShopProductVariants",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_ShopSettings_DepositPercent",
                schema: "shop",
                table: "ShopSettings",
                sql: "[DepositPercent] BETWEEN 10 AND 90");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ShopProducts_SewingExtraRial",
                schema: "shop",
                table: "ShopProducts",
                sql: "[SewingExtraRial] > 0");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_Rest",
                schema: "shop",
                table: "Orders",
                columns: new[] { "TenantId", "Status" },
                filter: "[RestRial] > 0")
                .Annotation("SqlServer:Include", new[] { "RestRial" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Orders_KeptRial",
                schema: "shop",
                table: "Orders",
                sql: "[KeptRial] >= 0 AND [KeptRial] <= [TotalRial]");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Orders_RestRial",
                schema: "shop",
                table: "Orders",
                sql: "[RestRial] >= 0 AND ([RestRial] = 0 OR [RestRial] < [TotalRial])");

            migrationBuilder.CreateIndex(
                name: "IX_OrderReturns_TenantId_RefundedAt_OrderId",
                schema: "shop",
                table: "OrderReturns",
                columns: new[] { "TenantId", "RefundedAt", "OrderId" })
                .Annotation("SqlServer:Include", new[] { "AmountRial", "OffRestRial" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_OrderReturns_OffRestRial",
                schema: "shop",
                table: "OrderReturns",
                sql: "[OffRestRial] >= 0 AND [OffRestRial] <= [AmountRial]");

            migrationBuilder.CreateIndex(
                name: "UX_OrderPayments_Paid",
                schema: "shop",
                table: "OrderPayments",
                columns: new[] { "TenantId", "OrderId", "IsRest" },
                unique: true,
                filter: "[Status] = 2 AND [RequiresRefund] = 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_OrderEvents_Kind",
                schema: "shop",
                table: "OrderEvents",
                sql: "[Kind] BETWEEN 1 AND 16");

            migrationBuilder.CreateIndex(
                name: "IX_StockAlerts_TenantId_CreatedAt",
                schema: "shop",
                table: "StockAlerts",
                columns: new[] { "TenantId", "CreatedAt" })
                .Annotation("SqlServer:Include", new[] { "Mobile", "IpHash" });

            migrationBuilder.CreateIndex(
                name: "IX_StockAlerts_TenantId_VariantId_Mobile",
                schema: "shop",
                table: "StockAlerts",
                columns: new[] { "TenantId", "VariantId", "Mobile" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StockAlerts",
                schema: "shop");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ShopSettings_DepositPercent",
                schema: "shop",
                table: "ShopSettings");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ShopProducts_SewingExtraRial",
                schema: "shop",
                table: "ShopProducts");

            migrationBuilder.DropIndex(
                name: "IX_Orders_Rest",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Orders_KeptRial",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Orders_RestRial",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_OrderReturns_TenantId_RefundedAt_OrderId",
                schema: "shop",
                table: "OrderReturns");

            migrationBuilder.DropCheckConstraint(
                name: "CK_OrderReturns_OffRestRial",
                schema: "shop",
                table: "OrderReturns");

            migrationBuilder.DropIndex(
                name: "UX_OrderPayments_Paid",
                schema: "shop",
                table: "OrderPayments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_OrderEvents_Kind",
                schema: "shop",
                table: "OrderEvents");

            migrationBuilder.DropColumn(
                name: "DepositPercent",
                schema: "shop",
                table: "ShopSettings");

            migrationBuilder.DropColumn(
                name: "OffersStockAlerts",
                schema: "shop",
                table: "ShopSettings");

            migrationBuilder.DropColumn(
                name: "SewingExtraRial",
                schema: "shop",
                table: "ShopProducts");

            migrationBuilder.DropColumn(
                name: "KeptRial",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "RestRial",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "OffRestRial",
                schema: "shop",
                table: "OrderReturns");

            migrationBuilder.DropColumn(
                name: "IsRest",
                schema: "shop",
                table: "OrderPayments");

            migrationBuilder.CreateIndex(
                name: "IX_OrderReturns_TenantId_RefundedAt_OrderId",
                schema: "shop",
                table: "OrderReturns",
                columns: new[] { "TenantId", "RefundedAt", "OrderId" })
                .Annotation("SqlServer:Include", new[] { "AmountRial" });

            migrationBuilder.CreateIndex(
                name: "UX_OrderPayments_Paid",
                schema: "shop",
                table: "OrderPayments",
                columns: new[] { "TenantId", "OrderId" },
                unique: true,
                filter: "[Status] = 2 AND [RequiresRefund] = 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_OrderEvents_Kind",
                schema: "shop",
                table: "OrderEvents",
                sql: "[Kind] BETWEEN 1 AND 14");
        }
    }
}
