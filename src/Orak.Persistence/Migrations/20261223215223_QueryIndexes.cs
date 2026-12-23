using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orak.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class QueryIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ShopProductVariants_TenantId_ProductId_SortOrder",
                schema: "shop",
                table: "ShopProductVariants");

            migrationBuilder.DropIndex(
                name: "IX_ShopProductImages_TenantId_ProductId",
                schema: "shop",
                table: "ShopProductImages");

            migrationBuilder.DropIndex(
                name: "IX_Orders_TenantId_CartDiscountId",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Orders_TenantId_CodeDiscountId",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Orders_TenantId_Mobile",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Orders_TenantId_PaidAt",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_OrderLines_TenantId_DiscountId",
                schema: "shop",
                table: "OrderLines");

            migrationBuilder.DropIndex(
                name: "IX_OrderLines_TenantId_OrderId_LineNumber",
                schema: "shop",
                table: "OrderLines");

            migrationBuilder.DropIndex(
                name: "IX_OrderEvents_TenantId_Kind_CreatedAt",
                schema: "shop",
                table: "OrderEvents");

            migrationBuilder.DropIndex(
                name: "IX_MediaAssets_TenantId_IsDeleted_CreatedAt",
                schema: "media",
                table: "MediaAssets");

            migrationBuilder.CreateIndex(
                name: "IX_ShopProductVariants_TenantId_ProductId_SortOrder",
                schema: "shop",
                table: "ShopProductVariants",
                columns: new[] { "TenantId", "ProductId", "SortOrder" })
                .Annotation("SqlServer:Include", new[] { "IsActive", "StockQuantity", "ColorName", "ColorHex" });

            migrationBuilder.CreateIndex(
                name: "IX_ShopProducts_TenantId_Status_CreatedAt",
                schema: "shop",
                table: "ShopProducts",
                columns: new[] { "TenantId", "Status", "CreatedAt" },
                descending: new[] { false, false, true })
                .Annotation("SqlServer:Include", new[] { "CategoryId", "SaleUnit", "UnitPriceRial", "MinQuantity", "LowStockQuantity", "IsFeatured", "SortOrder", "Name", "Composition", "UsageText" });

            migrationBuilder.CreateIndex(
                name: "IX_ShopProductImages_TenantId_ProductId",
                schema: "shop",
                table: "ShopProductImages",
                columns: new[] { "TenantId", "ProductId" },
                unique: true,
                filter: "[IsCover] = 1")
                .Annotation("SqlServer:Include", new[] { "MediaAssetId" });

            migrationBuilder.CreateIndex(
                name: "IX_Orders_TenantId_CartDiscountId",
                schema: "shop",
                table: "Orders",
                columns: new[] { "TenantId", "CartDiscountId" },
                filter: "[CartDiscountId] IS NOT NULL")
                .Annotation("SqlServer:Include", new[] { "Status", "PaidAt", "ItemsTotalRial", "DiscountRial" });

            migrationBuilder.CreateIndex(
                name: "IX_Orders_TenantId_CodeDiscountId",
                schema: "shop",
                table: "Orders",
                columns: new[] { "TenantId", "CodeDiscountId" },
                filter: "[CodeDiscountId] IS NOT NULL")
                .Annotation("SqlServer:Include", new[] { "Status", "PaidAt", "ItemsTotalRial", "DiscountRial" });

            migrationBuilder.CreateIndex(
                name: "IX_Orders_TenantId_CreatedAt",
                schema: "shop",
                table: "Orders",
                columns: new[] { "TenantId", "CreatedAt" },
                descending: new[] { false, true })
                .Annotation("SqlServer:Include", new[] { "ReferenceCode" });

            migrationBuilder.CreateIndex(
                name: "IX_Orders_TenantId_Mobile",
                schema: "shop",
                table: "Orders",
                columns: new[] { "TenantId", "Mobile" })
                .Annotation("SqlServer:Include", new[] { "PaidAt", "Status", "ItemsTotalRial", "DiscountRial" });

            migrationBuilder.CreateIndex(
                name: "IX_Orders_TenantId_PaidAt",
                schema: "shop",
                table: "Orders",
                columns: new[] { "TenantId", "PaidAt" },
                filter: "[PaidAt] IS NOT NULL")
                .Annotation("SqlServer:Include", new[] { "Status", "Source", "ItemsTotalRial", "DiscountRial" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderReturns_TenantId_RefundedAt_OrderId",
                schema: "shop",
                table: "OrderReturns",
                columns: new[] { "TenantId", "RefundedAt", "OrderId" })
                .Annotation("SqlServer:Include", new[] { "AmountRial" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderPayments_GivenUp",
                schema: "shop",
                table: "OrderPayments",
                columns: new[] { "TenantId", "OrderId" },
                filter: "[GivenUpAt] IS NOT NULL")
                .Annotation("SqlServer:Include", new[] { "Status", "GivenUpAt", "ReviewedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderPayments_TenantId_RefundedAt_OrderId",
                schema: "shop",
                table: "OrderPayments",
                columns: new[] { "TenantId", "RefundedAt", "OrderId" },
                filter: "[RequiresRefund] = 1")
                .Annotation("SqlServer:Include", new[] { "AmountRial", "RefundAmountRial" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderPayments_TenantId_VerifiedAt",
                schema: "shop",
                table: "OrderPayments",
                columns: new[] { "TenantId", "VerifiedAt" },
                filter: "[VerifiedAt] IS NOT NULL")
                .Annotation("SqlServer:Include", new[] { "OrderId", "Status", "Gateway", "BankReference", "AmountRial" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderLines_TenantId_DiscountId",
                schema: "shop",
                table: "OrderLines",
                columns: new[] { "TenantId", "DiscountId" },
                filter: "[DiscountId] IS NOT NULL")
                .Annotation("SqlServer:Include", new[] { "OrderId", "LineTotalRial", "OrderDiscountRial" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderLines_TenantId_OrderId_LineNumber",
                schema: "shop",
                table: "OrderLines",
                columns: new[] { "TenantId", "OrderId", "LineNumber" })
                .Annotation("SqlServer:Include", new[] { "ProductId", "VariantId", "ProductName", "ColorName", "SaleUnit", "Quantity", "LineTotalRial", "OrderDiscountRial" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderEvents_TenantId_Kind_CreatedAt",
                schema: "shop",
                table: "OrderEvents",
                columns: new[] { "TenantId", "Kind", "CreatedAt" })
                .Annotation("SqlServer:Include", new[] { "OrderId" });

            migrationBuilder.CreateIndex(
                name: "IX_MediaAssets_TenantId_IsDeleted_CreatedAt",
                schema: "media",
                table: "MediaAssets",
                columns: new[] { "TenantId", "IsDeleted", "CreatedAt" },
                descending: new[] { false, false, true })
                .Annotation("SqlServer:Include", new[] { "Status", "SizeBytes" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_At",
                schema: "platform",
                table: "AuditLogs",
                column: "At",
                descending: new bool[0]);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ShopProductVariants_TenantId_ProductId_SortOrder",
                schema: "shop",
                table: "ShopProductVariants");

            migrationBuilder.DropIndex(
                name: "IX_ShopProducts_TenantId_Status_CreatedAt",
                schema: "shop",
                table: "ShopProducts");

            migrationBuilder.DropIndex(
                name: "IX_ShopProductImages_TenantId_ProductId",
                schema: "shop",
                table: "ShopProductImages");

            migrationBuilder.DropIndex(
                name: "IX_Orders_TenantId_CartDiscountId",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Orders_TenantId_CodeDiscountId",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Orders_TenantId_CreatedAt",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Orders_TenantId_Mobile",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Orders_TenantId_PaidAt",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_OrderReturns_TenantId_RefundedAt_OrderId",
                schema: "shop",
                table: "OrderReturns");

            migrationBuilder.DropIndex(
                name: "IX_OrderPayments_GivenUp",
                schema: "shop",
                table: "OrderPayments");

            migrationBuilder.DropIndex(
                name: "IX_OrderPayments_TenantId_RefundedAt_OrderId",
                schema: "shop",
                table: "OrderPayments");

            migrationBuilder.DropIndex(
                name: "IX_OrderPayments_TenantId_VerifiedAt",
                schema: "shop",
                table: "OrderPayments");

            migrationBuilder.DropIndex(
                name: "IX_OrderLines_TenantId_DiscountId",
                schema: "shop",
                table: "OrderLines");

            migrationBuilder.DropIndex(
                name: "IX_OrderLines_TenantId_OrderId_LineNumber",
                schema: "shop",
                table: "OrderLines");

            migrationBuilder.DropIndex(
                name: "IX_OrderEvents_TenantId_Kind_CreatedAt",
                schema: "shop",
                table: "OrderEvents");

            migrationBuilder.DropIndex(
                name: "IX_MediaAssets_TenantId_IsDeleted_CreatedAt",
                schema: "media",
                table: "MediaAssets");

            migrationBuilder.DropIndex(
                name: "IX_AuditLogs_At",
                schema: "platform",
                table: "AuditLogs");

            migrationBuilder.CreateIndex(
                name: "IX_ShopProductVariants_TenantId_ProductId_SortOrder",
                schema: "shop",
                table: "ShopProductVariants",
                columns: new[] { "TenantId", "ProductId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_ShopProductImages_TenantId_ProductId",
                schema: "shop",
                table: "ShopProductImages",
                columns: new[] { "TenantId", "ProductId" },
                unique: true,
                filter: "[IsCover] = 1");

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

            migrationBuilder.CreateIndex(
                name: "IX_Orders_TenantId_Mobile",
                schema: "shop",
                table: "Orders",
                columns: new[] { "TenantId", "Mobile" });

            migrationBuilder.CreateIndex(
                name: "IX_Orders_TenantId_PaidAt",
                schema: "shop",
                table: "Orders",
                columns: new[] { "TenantId", "PaidAt" },
                filter: "[PaidAt] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OrderLines_TenantId_DiscountId",
                schema: "shop",
                table: "OrderLines",
                columns: new[] { "TenantId", "DiscountId" },
                filter: "[DiscountId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OrderLines_TenantId_OrderId_LineNumber",
                schema: "shop",
                table: "OrderLines",
                columns: new[] { "TenantId", "OrderId", "LineNumber" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderEvents_TenantId_Kind_CreatedAt",
                schema: "shop",
                table: "OrderEvents",
                columns: new[] { "TenantId", "Kind", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_MediaAssets_TenantId_IsDeleted_CreatedAt",
                schema: "media",
                table: "MediaAssets",
                columns: new[] { "TenantId", "IsDeleted", "CreatedAt" },
                descending: new[] { false, false, true });
        }
    }
}
