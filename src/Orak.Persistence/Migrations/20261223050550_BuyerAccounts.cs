using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orak.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BuyerAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ShowsLoginCode",
                schema: "shop",
                table: "ShopSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "BuyerId",
                schema: "shop",
                table: "Orders",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Buyers",
                schema: "shop",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Mobile = table.Column<string>(type: "nvarchar(11)", maxLength: 11, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Buyers", x => x.Id);
                    table.UniqueConstraint("AK_Buyers_TenantId_Id", x => new { x.TenantId, x.Id });
                });

            migrationBuilder.CreateTable(
                name: "BuyerAddresses",
                schema: "shop",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BuyerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Mobile = table.Column<string>(type: "nvarchar(11)", maxLength: 11, nullable: false),
                    Province = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    City = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Address = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    PostalCode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    LastUsedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BuyerAddresses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BuyerAddresses_Buyers_TenantId_BuyerId",
                        columns: x => new { x.TenantId, x.BuyerId },
                        principalSchema: "shop",
                        principalTable: "Buyers",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BuyerSessions",
                schema: "shop",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BuyerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TokenHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BuyerSessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BuyerSessions_Buyers_TenantId_BuyerId",
                        columns: x => new { x.TenantId, x.BuyerId },
                        principalSchema: "shop",
                        principalTable: "Buyers",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Orders_TenantId_BuyerId",
                schema: "shop",
                table: "Orders",
                columns: new[] { "TenantId", "BuyerId" });

            migrationBuilder.CreateIndex(
                name: "IX_BuyerAddresses_TenantId_BuyerId_LastUsedAt",
                schema: "shop",
                table: "BuyerAddresses",
                columns: new[] { "TenantId", "BuyerId", "LastUsedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Buyers_TenantId_Mobile",
                schema: "shop",
                table: "Buyers",
                columns: new[] { "TenantId", "Mobile" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BuyerSessions_TenantId_BuyerId",
                schema: "shop",
                table: "BuyerSessions",
                columns: new[] { "TenantId", "BuyerId" });

            migrationBuilder.CreateIndex(
                name: "IX_BuyerSessions_TenantId_TokenHash",
                schema: "shop",
                table: "BuyerSessions",
                columns: new[] { "TenantId", "TokenHash" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Orders_Buyers_TenantId_BuyerId",
                schema: "shop",
                table: "Orders",
                columns: new[] { "TenantId", "BuyerId" },
                principalSchema: "shop",
                principalTable: "Buyers",
                principalColumns: new[] { "TenantId", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Orders_Buyers_TenantId_BuyerId",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropTable(
                name: "BuyerAddresses",
                schema: "shop");

            migrationBuilder.DropTable(
                name: "BuyerSessions",
                schema: "shop");

            migrationBuilder.DropTable(
                name: "Buyers",
                schema: "shop");

            migrationBuilder.DropIndex(
                name: "IX_Orders_TenantId_BuyerId",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "ShowsLoginCode",
                schema: "shop",
                table: "ShopSettings");

            migrationBuilder.DropColumn(
                name: "BuyerId",
                schema: "shop",
                table: "Orders");
        }
    }
}
