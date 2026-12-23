using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orak.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PaymentSchedule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OrderPayments_TenantId_Status_CreatedAt",
                schema: "shop",
                table: "OrderPayments");

            migrationBuilder.AddColumn<DateTime>(
                name: "NextCheckAt",
                schema: "shop",
                table: "OrderPayments",
                type: "datetime2(3)",
                nullable: true);

            // Open payments are asked about at once. In a statement of its own, because the script for the server is compiled
            // as a whole, before the column exists.
            migrationBuilder.Sql("EXEC(N'UPDATE [shop].[OrderPayments] SET [NextCheckAt] = [CreatedAt] WHERE [Status] = 1');");

            // How the sessions that exist were opened is not known, so they end where codes are not shown.
            migrationBuilder.AddColumn<bool>(
                name: "IsByShownCode",
                schema: "shop",
                table: "BuyerSessions",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderPayments_TenantId_NextCheckAt",
                schema: "shop",
                table: "OrderPayments",
                columns: new[] { "TenantId", "NextCheckAt" },
                filter: "[NextCheckAt] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OrderPayments_TenantId_NextCheckAt",
                schema: "shop",
                table: "OrderPayments");

            migrationBuilder.DropColumn(
                name: "NextCheckAt",
                schema: "shop",
                table: "OrderPayments");

            migrationBuilder.DropColumn(
                name: "IsByShownCode",
                schema: "shop",
                table: "BuyerSessions");

            migrationBuilder.CreateIndex(
                name: "IX_OrderPayments_TenantId_Status_CreatedAt",
                schema: "shop",
                table: "OrderPayments",
                columns: new[] { "TenantId", "Status", "CreatedAt" });
        }
    }
}
