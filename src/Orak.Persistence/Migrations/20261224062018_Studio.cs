using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orak.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Studio : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Tenants_Vertical",
                schema: "platform",
                table: "Tenants");

            migrationBuilder.EnsureSchema(
                name: "studio");

            migrationBuilder.CreateTable(
                name: "CommonQuestions",
                schema: "studio",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Question = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Answer = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    IsShown = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommonQuestions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Offerings",
                schema: "studio",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Slug = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Summary = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    BodyHtml = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PriceText = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CoverMediaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    SeoTitle = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    SeoDescription = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Offerings", x => x.Id);
                    table.UniqueConstraint("AK_Offerings_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.CheckConstraint("CK_Offerings_Status", "[Status] IN (1, 2, 3)");
                });

            migrationBuilder.CreateTable(
                name: "TeamMembers",
                schema: "studio",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Role = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    PhotoMediaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsShown = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TeamMembers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Testimonials",
                schema: "studio",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Author = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Occasion = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Body = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    IsShown = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Testimonials", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Films",
                schema: "studio",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    OfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Source = table.Column<byte>(type: "tinyint", nullable: false),
                    FileId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FileBytes = table.Column<long>(type: "bigint", nullable: true),
                    EmbedAddress = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    DurationSeconds = table.Column<int>(type: "int", nullable: true),
                    CoverMediaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsPublic = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Films", x => x.Id);
                    table.UniqueConstraint("AK_Films_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.CheckConstraint("CK_Films_Source", "([Source] = 1 AND [FileId] IS NOT NULL AND [EmbedAddress] IS NULL) OR ([Source] = 2 AND [FileId] IS NULL AND [EmbedAddress] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_Films_Offerings_TenantId_OfferingId",
                        columns: x => new { x.TenantId, x.OfferingId },
                        principalSchema: "studio",
                        principalTable: "Offerings",
                        principalColumns: new[] { "TenantId", "Id" });
                });

            migrationBuilder.CreateTable(
                name: "StudioRequests",
                schema: "studio",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FormId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReferenceCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Kind = table.Column<byte>(type: "tinyint", nullable: false),
                    Source = table.Column<byte>(type: "tinyint", nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Mobile = table.Column<string>(type: "nvarchar(11)", maxLength: 11, nullable: false),
                    OfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OfferingTitle = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    EventText = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    City = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Message = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    AssignedTo = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FollowUpOn = table.Column<DateOnly>(type: "date", nullable: true),
                    IpHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    Automation = table.Column<byte>(type: "tinyint", nullable: false),
                    AutomationAttempts = table.Column<int>(type: "int", nullable: false),
                    AutomationNextAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    AutomationReference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudioRequests", x => x.Id);
                    table.UniqueConstraint("AK_StudioRequests_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.CheckConstraint("CK_StudioRequests_Automation", "[Automation] BETWEEN 1 AND 4");
                    table.CheckConstraint("CK_StudioRequests_Kind", "[Kind] IN (1, 2)");
                    table.CheckConstraint("CK_StudioRequests_Source", "[Source] BETWEEN 1 AND 4");
                    table.CheckConstraint("CK_StudioRequests_Status", "[Status] BETWEEN 1 AND 6");
                    table.ForeignKey(
                        name: "FK_StudioRequests_Offerings_TenantId_OfferingId",
                        columns: x => new { x.TenantId, x.OfferingId },
                        principalSchema: "studio",
                        principalTable: "Offerings",
                        principalColumns: new[] { "TenantId", "Id" });
                });

            migrationBuilder.CreateTable(
                name: "PortfolioItems",
                schema: "studio",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Slug = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    OfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Summary = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    BodyHtml = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Place = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    DateText = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    FilmId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsFeatured = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    SeoTitle = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    SeoDescription = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PortfolioItems", x => x.Id);
                    table.UniqueConstraint("AK_PortfolioItems_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.CheckConstraint("CK_PortfolioItems_Status", "[Status] IN (1, 2, 3)");
                    table.ForeignKey(
                        name: "FK_PortfolioItems_Films_TenantId_FilmId",
                        columns: x => new { x.TenantId, x.FilmId },
                        principalSchema: "studio",
                        principalTable: "Films",
                        principalColumns: new[] { "TenantId", "Id" });
                    table.ForeignKey(
                        name: "FK_PortfolioItems_Offerings_TenantId_OfferingId",
                        columns: x => new { x.TenantId, x.OfferingId },
                        principalSchema: "studio",
                        principalTable: "Offerings",
                        principalColumns: new[] { "TenantId", "Id" });
                });

            migrationBuilder.CreateTable(
                name: "StudioSettings",
                schema: "studio",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HeroTitle = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    HeroText = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    HeroMediaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ShowreelFilmId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AboutHtml = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AboutMediaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FiguresJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    BookingAddress = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    LinkDays = table.Column<int>(type: "int", nullable: false),
                    ShowsViewingCode = table.Column<bool>(type: "bit", nullable: false),
                    SendsToAutomation = table.Column<bool>(type: "bit", nullable: false),
                    AutomationKeyProtected = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudioSettings", x => x.Id);
                    table.CheckConstraint("CK_StudioSettings_FiguresJson", "ISJSON([FiguresJson]) = 1");
                    table.CheckConstraint("CK_StudioSettings_LinkDays", "[LinkDays] BETWEEN 1 AND 90");
                    table.ForeignKey(
                        name: "FK_StudioSettings_Films_TenantId_ShowreelFilmId",
                        columns: x => new { x.TenantId, x.ShowreelFilmId },
                        principalSchema: "studio",
                        principalTable: "Films",
                        principalColumns: new[] { "TenantId", "Id" });
                });

            migrationBuilder.CreateTable(
                name: "StudioRequestEvents",
                schema: "studio",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<byte>(type: "tinyint", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudioRequestEvents", x => x.Id);
                    table.CheckConstraint("CK_StudioRequestEvents_Kind", "[Kind] BETWEEN 1 AND 9");
                    table.ForeignKey(
                        name: "FK_StudioRequestEvents_StudioRequests_TenantId_RequestId",
                        columns: x => new { x.TenantId, x.RequestId },
                        principalSchema: "studio",
                        principalTable: "StudioRequests",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ViewingLinks",
                schema: "studio",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Token = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    Mobile = table.Column<string>(type: "nvarchar(11)", maxLength: 11, nullable: false),
                    Message = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RevokedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    OpenCount = table.Column<int>(type: "int", nullable: false),
                    FirstOpenedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    LastOpenedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ViewingLinks", x => x.Id);
                    table.UniqueConstraint("AK_ViewingLinks_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.ForeignKey(
                        name: "FK_ViewingLinks_StudioRequests_TenantId_RequestId",
                        columns: x => new { x.TenantId, x.RequestId },
                        principalSchema: "studio",
                        principalTable: "StudioRequests",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PortfolioImages",
                schema: "studio",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MediaAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PortfolioImages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PortfolioImages_PortfolioItems_TenantId_ItemId",
                        columns: x => new { x.TenantId, x.ItemId },
                        principalSchema: "studio",
                        principalTable: "PortfolioItems",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ViewingLinkFilms",
                schema: "studio",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LinkId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FilmId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    ViewCount = table.Column<int>(type: "int", nullable: false),
                    LastViewedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ViewingLinkFilms", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ViewingLinkFilms_Films_TenantId_FilmId",
                        columns: x => new { x.TenantId, x.FilmId },
                        principalSchema: "studio",
                        principalTable: "Films",
                        principalColumns: new[] { "TenantId", "Id" });
                    table.ForeignKey(
                        name: "FK_ViewingLinkFilms_ViewingLinks_TenantId_LinkId",
                        columns: x => new { x.TenantId, x.LinkId },
                        principalSchema: "studio",
                        principalTable: "ViewingLinks",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Tenants_Vertical",
                schema: "platform",
                table: "Tenants",
                sql: "[Vertical] IN (1, 2, 3, 4)");

            migrationBuilder.CreateIndex(
                name: "IX_CommonQuestions_TenantId_SortOrder",
                schema: "studio",
                table: "CommonQuestions",
                columns: new[] { "TenantId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_Films_TenantId_FileId",
                schema: "studio",
                table: "Films",
                columns: new[] { "TenantId", "FileId" },
                unique: true,
                filter: "[FileId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Films_TenantId_OfferingId",
                schema: "studio",
                table: "Films",
                columns: new[] { "TenantId", "OfferingId" });

            migrationBuilder.CreateIndex(
                name: "IX_Films_TenantId_SortOrder",
                schema: "studio",
                table: "Films",
                columns: new[] { "TenantId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_Offerings_TenantId_Slug",
                schema: "studio",
                table: "Offerings",
                columns: new[] { "TenantId", "Slug" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Offerings_TenantId_Status_SortOrder",
                schema: "studio",
                table: "Offerings",
                columns: new[] { "TenantId", "Status", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_PortfolioImages_TenantId_ItemId_SortOrder",
                schema: "studio",
                table: "PortfolioImages",
                columns: new[] { "TenantId", "ItemId", "SortOrder" })
                .Annotation("SqlServer:Include", new[] { "MediaAssetId" });

            migrationBuilder.CreateIndex(
                name: "IX_PortfolioItems_TenantId_FilmId",
                schema: "studio",
                table: "PortfolioItems",
                columns: new[] { "TenantId", "FilmId" });

            migrationBuilder.CreateIndex(
                name: "IX_PortfolioItems_TenantId_OfferingId",
                schema: "studio",
                table: "PortfolioItems",
                columns: new[] { "TenantId", "OfferingId" });

            migrationBuilder.CreateIndex(
                name: "IX_PortfolioItems_TenantId_Slug",
                schema: "studio",
                table: "PortfolioItems",
                columns: new[] { "TenantId", "Slug" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PortfolioItems_TenantId_Status_SortOrder",
                schema: "studio",
                table: "PortfolioItems",
                columns: new[] { "TenantId", "Status", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_StudioRequestEvents_TenantId_RequestId",
                schema: "studio",
                table: "StudioRequestEvents",
                columns: new[] { "TenantId", "RequestId" });

            migrationBuilder.CreateIndex(
                name: "IX_StudioRequests_TenantId_AutomationNextAt",
                schema: "studio",
                table: "StudioRequests",
                columns: new[] { "TenantId", "AutomationNextAt" },
                filter: "[AutomationNextAt] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_StudioRequests_TenantId_CreatedAt",
                schema: "studio",
                table: "StudioRequests",
                columns: new[] { "TenantId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_StudioRequests_TenantId_FollowUpOn",
                schema: "studio",
                table: "StudioRequests",
                columns: new[] { "TenantId", "FollowUpOn" },
                filter: "[FollowUpOn] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_StudioRequests_TenantId_FormId",
                schema: "studio",
                table: "StudioRequests",
                columns: new[] { "TenantId", "FormId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudioRequests_TenantId_Mobile",
                schema: "studio",
                table: "StudioRequests",
                columns: new[] { "TenantId", "Mobile" });

            migrationBuilder.CreateIndex(
                name: "IX_StudioRequests_TenantId_OfferingId",
                schema: "studio",
                table: "StudioRequests",
                columns: new[] { "TenantId", "OfferingId" });

            migrationBuilder.CreateIndex(
                name: "IX_StudioRequests_TenantId_ReferenceCode",
                schema: "studio",
                table: "StudioRequests",
                columns: new[] { "TenantId", "ReferenceCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudioRequests_TenantId_Status_CreatedAt",
                schema: "studio",
                table: "StudioRequests",
                columns: new[] { "TenantId", "Status", "CreatedAt" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_StudioSettings_TenantId",
                schema: "studio",
                table: "StudioSettings",
                column: "TenantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudioSettings_TenantId_ShowreelFilmId",
                schema: "studio",
                table: "StudioSettings",
                columns: new[] { "TenantId", "ShowreelFilmId" });

            migrationBuilder.CreateIndex(
                name: "IX_TeamMembers_TenantId_SortOrder",
                schema: "studio",
                table: "TeamMembers",
                columns: new[] { "TenantId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_Testimonials_TenantId_SortOrder",
                schema: "studio",
                table: "Testimonials",
                columns: new[] { "TenantId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_ViewingLinkFilms_TenantId_FilmId",
                schema: "studio",
                table: "ViewingLinkFilms",
                columns: new[] { "TenantId", "FilmId" });

            migrationBuilder.CreateIndex(
                name: "IX_ViewingLinkFilms_TenantId_LinkId_FilmId",
                schema: "studio",
                table: "ViewingLinkFilms",
                columns: new[] { "TenantId", "LinkId", "FilmId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ViewingLinks_TenantId_RequestId",
                schema: "studio",
                table: "ViewingLinks",
                columns: new[] { "TenantId", "RequestId" });

            migrationBuilder.CreateIndex(
                name: "IX_ViewingLinks_TenantId_Token",
                schema: "studio",
                table: "ViewingLinks",
                columns: new[] { "TenantId", "Token" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CommonQuestions",
                schema: "studio");

            migrationBuilder.DropTable(
                name: "PortfolioImages",
                schema: "studio");

            migrationBuilder.DropTable(
                name: "StudioRequestEvents",
                schema: "studio");

            migrationBuilder.DropTable(
                name: "StudioSettings",
                schema: "studio");

            migrationBuilder.DropTable(
                name: "TeamMembers",
                schema: "studio");

            migrationBuilder.DropTable(
                name: "Testimonials",
                schema: "studio");

            migrationBuilder.DropTable(
                name: "ViewingLinkFilms",
                schema: "studio");

            migrationBuilder.DropTable(
                name: "PortfolioItems",
                schema: "studio");

            migrationBuilder.DropTable(
                name: "ViewingLinks",
                schema: "studio");

            migrationBuilder.DropTable(
                name: "Films",
                schema: "studio");

            migrationBuilder.DropTable(
                name: "StudioRequests",
                schema: "studio");

            migrationBuilder.DropTable(
                name: "Offerings",
                schema: "studio");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Tenants_Vertical",
                schema: "platform",
                table: "Tenants");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Tenants_Vertical",
                schema: "platform",
                table: "Tenants",
                sql: "[Vertical] IN (1, 2, 3)");
        }
    }
}
