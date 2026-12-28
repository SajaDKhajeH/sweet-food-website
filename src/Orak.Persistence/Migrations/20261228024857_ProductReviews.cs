using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orak.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ProductReviews : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "OffersReviews",
                schema: "shop",
                table: "ShopSettings",
                type: "bit",
                nullable: false,
                defaultValue: true); // On for the shops there are, as it is for a new one.

            migrationBuilder.CreateTable(
                name: "ProductReviews",
                schema: "shop",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrderLineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Mobile = table.Column<string>(type: "varchar(11)", unicode: false, maxLength: 11, nullable: false),
                    Rating = table.Column<int>(type: "int", nullable: false),
                    Text = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    DisplayName = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    Fit = table.Column<int>(type: "int", nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    RejectReason = table.Column<int>(type: "int", nullable: true),
                    Reply = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    WrittenAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductReviews", x => x.Id);
                    table.CheckConstraint("CK_ProductReviews_Fit", "[Fit] BETWEEN 1 AND 3");
                    table.CheckConstraint("CK_ProductReviews_Rating", "[Rating] BETWEEN 1 AND 5");
                    table.CheckConstraint("CK_ProductReviews_Status", "([Status] IN (1, 2) AND [RejectReason] IS NULL) OR ([Status] = 3 AND [RejectReason] IS NOT NULL AND [RejectReason] BETWEEN 1 AND 4)");
                    table.ForeignKey(
                        name: "FK_ProductReviews_OrderLines_TenantId_OrderLineId",
                        columns: x => new { x.TenantId, x.OrderLineId },
                        principalSchema: "shop",
                        principalTable: "OrderLines",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ProductReviews_ShopProducts_TenantId_ProductId",
                        columns: x => new { x.TenantId, x.ProductId },
                        principalSchema: "shop",
                        principalTable: "ShopProducts",
                        principalColumns: new[] { "TenantId", "Id" });
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProductReviews_TenantId_OrderLineId",
                schema: "shop",
                table: "ProductReviews",
                columns: new[] { "TenantId", "OrderLineId" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductReviews_TenantId_ProductId_Mobile",
                schema: "shop",
                table: "ProductReviews",
                columns: new[] { "TenantId", "ProductId", "Mobile" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductReviews_TenantId_Status_ProductId_WrittenAt",
                schema: "shop",
                table: "ProductReviews",
                columns: new[] { "TenantId", "Status", "ProductId", "WrittenAt" })
                .Annotation("SqlServer:Include", new[] { "Rating", "Fit" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProductReviews",
                schema: "shop");

            migrationBuilder.DropColumn(
                name: "OffersReviews",
                schema: "shop",
                table: "ShopSettings");
        }
    }
}
