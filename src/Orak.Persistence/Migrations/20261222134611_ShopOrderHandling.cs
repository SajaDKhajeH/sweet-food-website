using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orak.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ShopOrderHandling : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TrackingCode",
                schema: "shop",
                table: "Orders",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RefundNote",
                schema: "shop",
                table: "OrderPayments",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RefundReference",
                schema: "shop",
                table: "OrderPayments",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RefundedAt",
                schema: "shop",
                table: "OrderPayments",
                type: "datetime2(3)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TrackingCode",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "RefundNote",
                schema: "shop",
                table: "OrderPayments");

            migrationBuilder.DropColumn(
                name: "RefundReference",
                schema: "shop",
                table: "OrderPayments");

            migrationBuilder.DropColumn(
                name: "RefundedAt",
                schema: "shop",
                table: "OrderPayments");
        }
    }
}
