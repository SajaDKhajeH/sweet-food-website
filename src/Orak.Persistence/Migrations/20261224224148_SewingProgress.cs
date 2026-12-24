using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orak.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SewingProgress : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_MediaAssets_TenantId_IsDeleted_CreatedAt",
                schema: "media",
                table: "MediaAssets");

            migrationBuilder.AddColumn<bool>(
                name: "IsPrivate",
                schema: "media",
                table: "MediaAssets",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "SewingSteps",
                schema: "shop",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrderLineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Stage = table.Column<int>(type: "int", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SewingSteps", x => x.Id);
                    table.UniqueConstraint("AK_SewingSteps_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.CheckConstraint("CK_SewingSteps_Stage", "[Stage] BETWEEN 1 AND 4");
                    table.ForeignKey(
                        name: "FK_SewingSteps_OrderLines_TenantId_OrderLineId",
                        columns: x => new { x.TenantId, x.OrderLineId },
                        principalSchema: "shop",
                        principalTable: "OrderLines",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SewingPhotos",
                schema: "shop",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SewingStepId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MediaAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SewingPhotos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SewingPhotos_SewingSteps_TenantId_SewingStepId",
                        columns: x => new { x.TenantId, x.SewingStepId },
                        principalSchema: "shop",
                        principalTable: "SewingSteps",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MediaAssets_TenantId_IsDeleted_CreatedAt",
                schema: "media",
                table: "MediaAssets",
                columns: new[] { "TenantId", "IsDeleted", "CreatedAt" },
                descending: new[] { false, false, true })
                .Annotation("SqlServer:Include", new[] { "Status", "SizeBytes", "IsPrivate" });

            migrationBuilder.CreateIndex(
                name: "IX_SewingPhotos_TenantId_MediaAssetId",
                schema: "shop",
                table: "SewingPhotos",
                columns: new[] { "TenantId", "MediaAssetId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SewingPhotos_TenantId_SewingStepId_SortOrder",
                schema: "shop",
                table: "SewingPhotos",
                columns: new[] { "TenantId", "SewingStepId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_SewingSteps_TenantId_OrderLineId_Stage",
                schema: "shop",
                table: "SewingSteps",
                columns: new[] { "TenantId", "OrderLineId", "Stage" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SewingPhotos",
                schema: "shop");

            migrationBuilder.DropTable(
                name: "SewingSteps",
                schema: "shop");

            migrationBuilder.DropIndex(
                name: "IX_MediaAssets_TenantId_IsDeleted_CreatedAt",
                schema: "media",
                table: "MediaAssets");

            migrationBuilder.DropColumn(
                name: "IsPrivate",
                schema: "media",
                table: "MediaAssets");

            migrationBuilder.CreateIndex(
                name: "IX_MediaAssets_TenantId_IsDeleted_CreatedAt",
                schema: "media",
                table: "MediaAssets",
                columns: new[] { "TenantId", "IsDeleted", "CreatedAt" },
                descending: new[] { false, false, true })
                .Annotation("SqlServer:Include", new[] { "Status", "SizeBytes" });
        }
    }
}
