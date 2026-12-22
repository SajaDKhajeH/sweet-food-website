using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orak.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MediaUsage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MediaUsages",
                schema: "media",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MediaAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MediaUsages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MediaUsages_MediaAssets_TenantId_MediaAssetId",
                        columns: x => new { x.TenantId, x.MediaAssetId },
                        principalSchema: "media",
                        principalTable: "MediaAssets",
                        principalColumns: new[] { "TenantId", "Id" });
                });

            migrationBuilder.CreateIndex(
                name: "IX_MediaUsages_TenantId_MediaAssetId_OwnerType_OwnerId",
                schema: "media",
                table: "MediaUsages",
                columns: new[] { "TenantId", "MediaAssetId", "OwnerType", "OwnerId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MediaUsages_TenantId_OwnerType_OwnerId",
                schema: "media",
                table: "MediaUsages",
                columns: new[] { "TenantId", "OwnerType", "OwnerId" });

            // The images that are in use already. Texts have none yet: the editor had no button for them.
            migrationBuilder.Sql(
                """
                INSERT INTO [media].[MediaUsages] ([Id], [TenantId], [MediaAssetId], [OwnerType], [OwnerId], [CreatedAt])
                SELECT NEWID(), [used].[TenantId], [used].[MediaAssetId], [used].[OwnerType], [used].[OwnerId], SYSUTCDATETIME()
                FROM (
                    SELECT [TenantId], [LogoMediaId] AS [MediaAssetId], N'SiteSettings' AS [OwnerType], [Id] AS [OwnerId]
                    FROM [content].[SiteSettings]
                    UNION
                    SELECT [TenantId], [HeroMediaId], N'ShopSettings', [Id] FROM [shop].[ShopSettings]
                    UNION
                    SELECT [TenantId], [ImageMediaId], N'ShopCategory', [Id] FROM [shop].[ShopCategories]
                    UNION
                    SELECT [TenantId], [MediaAssetId], N'ShopProduct', [ProductId] FROM [shop].[ShopProductImages]
                    UNION
                    SELECT [TenantId], [ImageMediaId], N'ShopProduct', [ProductId] FROM [shop].[ShopProductVariants]
                ) AS [used]
                INNER JOIN [media].[MediaAssets] AS [asset]
                    ON [asset].[TenantId] = [used].[TenantId] AND [asset].[Id] = [used].[MediaAssetId];
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MediaUsages",
                schema: "media");
        }
    }
}
