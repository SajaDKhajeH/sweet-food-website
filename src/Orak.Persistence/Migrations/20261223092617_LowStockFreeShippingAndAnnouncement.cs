using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orak.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LowStockFreeShippingAndAnnouncement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AnnouncementEndsAt",
                schema: "content",
                table: "SiteSettings",
                type: "datetime2(3)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AnnouncementLink",
                schema: "content",
                table: "SiteSettings",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AnnouncementText",
                schema: "content",
                table: "SiteSettings",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NotificationMobile2",
                schema: "content",
                table: "SiteSettings",
                type: "nvarchar(11)",
                maxLength: 11,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NotificationMobile3",
                schema: "content",
                table: "SiteSettings",
                type: "nvarchar(11)",
                maxLength: 11,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "LowStockQuantity",
                schema: "shop",
                table: "ShopSettings",
                type: "decimal(9,2)",
                precision: 9,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "LowStockQuantity",
                schema: "shop",
                table: "ShopProducts",
                type: "decimal(9,2)",
                precision: 9,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "FreeFromRial",
                schema: "shop",
                table: "ShippingMethods",
                type: "decimal(18,0)",
                precision: 18,
                scale: 0,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_ShopSettings_LowStockQuantity",
                schema: "shop",
                table: "ShopSettings",
                sql: "[LowStockQuantity] > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ShopProducts_LowStockQuantity",
                schema: "shop",
                table: "ShopProducts",
                sql: "[LowStockQuantity] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ShippingMethods_FreeFromRial",
                schema: "shop",
                table: "ShippingMethods",
                sql: "[FreeFromRial] IS NULL OR ([FreeFromRial] > 0 AND [IsPaidToCarrier] = 0)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ShopSettings_LowStockQuantity",
                schema: "shop",
                table: "ShopSettings");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ShopProducts_LowStockQuantity",
                schema: "shop",
                table: "ShopProducts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ShippingMethods_FreeFromRial",
                schema: "shop",
                table: "ShippingMethods");

            migrationBuilder.DropColumn(
                name: "AnnouncementEndsAt",
                schema: "content",
                table: "SiteSettings");

            migrationBuilder.DropColumn(
                name: "AnnouncementLink",
                schema: "content",
                table: "SiteSettings");

            migrationBuilder.DropColumn(
                name: "AnnouncementText",
                schema: "content",
                table: "SiteSettings");

            migrationBuilder.DropColumn(
                name: "NotificationMobile2",
                schema: "content",
                table: "SiteSettings");

            migrationBuilder.DropColumn(
                name: "NotificationMobile3",
                schema: "content",
                table: "SiteSettings");

            migrationBuilder.DropColumn(
                name: "LowStockQuantity",
                schema: "shop",
                table: "ShopSettings");

            migrationBuilder.DropColumn(
                name: "LowStockQuantity",
                schema: "shop",
                table: "ShopProducts");

            migrationBuilder.DropColumn(
                name: "FreeFromRial",
                schema: "shop",
                table: "ShippingMethods");
        }
    }
}
