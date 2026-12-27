using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orak.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InstallmentPayments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DigipayCredentialsProtected",
                schema: "shop",
                table: "ShopSettings",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "OffersDigipay",
                schema: "shop",
                table: "ShopSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "OffersSnappPay",
                schema: "shop",
                table: "ShopSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "SnappPayCredentialsProtected",
                schema: "shop",
                table: "ShopSettings",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeliveryReportAt",
                schema: "shop",
                table: "OrderPayments",
                type: "datetime2(3)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeliveryReportedAt",
                schema: "shop",
                table: "OrderPayments",
                type: "datetime2(3)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GatewayReturn",
                schema: "shop",
                table: "OrderPayments",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GatewayToken",
                schema: "shop",
                table: "OrderPayments",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderPayments_TenantId_DeliveryReportAt",
                schema: "shop",
                table: "OrderPayments",
                columns: new[] { "TenantId", "DeliveryReportAt" },
                filter: "[DeliveryReportAt] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OrderPayments_TenantId_DeliveryReportAt",
                schema: "shop",
                table: "OrderPayments");

            migrationBuilder.DropColumn(
                name: "DigipayCredentialsProtected",
                schema: "shop",
                table: "ShopSettings");

            migrationBuilder.DropColumn(
                name: "OffersDigipay",
                schema: "shop",
                table: "ShopSettings");

            migrationBuilder.DropColumn(
                name: "OffersSnappPay",
                schema: "shop",
                table: "ShopSettings");

            migrationBuilder.DropColumn(
                name: "SnappPayCredentialsProtected",
                schema: "shop",
                table: "ShopSettings");

            migrationBuilder.DropColumn(
                name: "DeliveryReportAt",
                schema: "shop",
                table: "OrderPayments");

            migrationBuilder.DropColumn(
                name: "DeliveryReportedAt",
                schema: "shop",
                table: "OrderPayments");

            migrationBuilder.DropColumn(
                name: "GatewayReturn",
                schema: "shop",
                table: "OrderPayments");

            migrationBuilder.DropColumn(
                name: "GatewayToken",
                schema: "shop",
                table: "OrderPayments");
        }
    }
}
