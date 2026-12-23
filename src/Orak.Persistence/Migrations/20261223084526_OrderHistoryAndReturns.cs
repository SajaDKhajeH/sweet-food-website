using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orak.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OrderHistoryAndReturns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "RelatedEntityId",
                schema: "forms",
                table: "OutboxMessages",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CancelReason",
                schema: "shop",
                table: "Orders",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Source",
                schema: "shop",
                table: "Orders",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<DateTime>(
                name: "GivenUpAt",
                schema: "shop",
                table: "OrderPayments",
                type: "datetime2(3)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "RefundAmountRial",
                schema: "shop",
                table: "OrderPayments",
                type: "decimal(18,0)",
                precision: 18,
                scale: 0,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewNote",
                schema: "shop",
                table: "OrderPayments",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReviewedAt",
                schema: "shop",
                table: "OrderPayments",
                type: "datetime2(3)",
                nullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_OrderLines_TenantId_Id",
                schema: "shop",
                table: "OrderLines",
                columns: new[] { "TenantId", "Id" });

            migrationBuilder.CreateTable(
                name: "OrderEvents",
                schema: "shop",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderEvents", x => x.Id);
                    table.CheckConstraint("CK_OrderEvents_Kind", "[Kind] BETWEEN 1 AND 14");
                    table.ForeignKey(
                        name: "FK_OrderEvents_Orders_TenantId_OrderId",
                        columns: x => new { x.TenantId, x.OrderId },
                        principalSchema: "shop",
                        principalTable: "Orders",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OrderReturns",
                schema: "shop",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reason = table.Column<int>(type: "int", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    AmountRial = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    RefundedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    RefundReference = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderReturns", x => x.Id);
                    table.UniqueConstraint("AK_OrderReturns_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.CheckConstraint("CK_OrderReturns_AmountRial", "[AmountRial] >= 0");
                    table.CheckConstraint("CK_OrderReturns_Reason", "[Reason] BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_OrderReturns_Orders_TenantId_OrderId",
                        columns: x => new { x.TenantId, x.OrderId },
                        principalSchema: "shop",
                        principalTable: "Orders",
                        principalColumns: new[] { "TenantId", "Id" });
                });

            migrationBuilder.CreateTable(
                name: "OrderReturnLines",
                schema: "shop",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrderReturnId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrderLineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                    AmountRial = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    IsRestocked = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderReturnLines", x => x.Id);
                    table.CheckConstraint("CK_OrderReturnLines_AmountRial", "[AmountRial] >= 0");
                    table.CheckConstraint("CK_OrderReturnLines_Quantity", "[Quantity] > 0");
                    table.ForeignKey(
                        name: "FK_OrderReturnLines_OrderLines_TenantId_OrderLineId",
                        columns: x => new { x.TenantId, x.OrderLineId },
                        principalSchema: "shop",
                        principalTable: "OrderLines",
                        principalColumns: new[] { "TenantId", "Id" });
                    table.ForeignKey(
                        name: "FK_OrderReturnLines_OrderReturns_TenantId_OrderReturnId",
                        columns: x => new { x.TenantId, x.OrderReturnId },
                        principalSchema: "shop",
                        principalTable: "OrderReturns",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_TenantId_RelatedEntityId",
                schema: "forms",
                table: "OutboxMessages",
                columns: new[] { "TenantId", "RelatedEntityId" },
                filter: "[RelatedEntityId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_TenantId_PaidAt",
                schema: "shop",
                table: "Orders",
                columns: new[] { "TenantId", "PaidAt" },
                filter: "[PaidAt] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Orders_CancelReason",
                schema: "shop",
                table: "Orders",
                sql: "[CancelReason] BETWEEN 1 AND 4");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Orders_Source",
                schema: "shop",
                table: "Orders",
                sql: "[Source] BETWEEN 1 AND 3");

            migrationBuilder.CreateIndex(
                name: "IX_OrderEvents_TenantId_Kind_CreatedAt",
                schema: "shop",
                table: "OrderEvents",
                columns: new[] { "TenantId", "Kind", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderEvents_TenantId_OrderId",
                schema: "shop",
                table: "OrderEvents",
                columns: new[] { "TenantId", "OrderId" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderReturnLines_TenantId_OrderLineId",
                schema: "shop",
                table: "OrderReturnLines",
                columns: new[] { "TenantId", "OrderLineId" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderReturnLines_TenantId_OrderReturnId",
                schema: "shop",
                table: "OrderReturnLines",
                columns: new[] { "TenantId", "OrderReturnId" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderReturns_TenantId_CreatedAt",
                schema: "shop",
                table: "OrderReturns",
                columns: new[] { "TenantId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderReturns_TenantId_OrderId",
                schema: "shop",
                table: "OrderReturns",
                columns: new[] { "TenantId", "OrderId" });

            // What happened before this table existed is only in the audit log. In statements of their own, because the
            // script for the server is compiled as a whole, before the table exists.
            migrationBuilder.Sql(
                """
                EXEC(N'INSERT INTO [shop].[OrderEvents] ([Id], [TenantId], [OrderId], [Kind], [CreatedAt], [CreatedBy])
                SELECT NEWID(), o.[TenantId], o.[Id], k.[Kind], a.[At], a.[ActorUserId]
                FROM [platform].[AuditLogs] a
                JOIN [shop].[Orders] o ON o.[TenantId] = a.[TenantId] AND o.[Id] = a.[EntityId]
                CROSS APPLY (SELECT CASE
                    WHEN a.[Action] = N''Order.Paid'' THEN 1
                    WHEN a.[Action] = N''Order.StatusChanged'' AND JSON_VALUE(a.[DetailsJson], ''$.status'') = N''Preparing'' THEN 2
                    WHEN a.[Action] = N''Order.StatusChanged'' AND JSON_VALUE(a.[DetailsJson], ''$.status'') = N''Shipped'' THEN 3
                    WHEN a.[Action] = N''Order.StatusChanged'' AND JSON_VALUE(a.[DetailsJson], ''$.status'') = N''Delivered'' THEN 4
                    WHEN a.[Action] = N''Order.Cancelled'' THEN 5
                    WHEN a.[Action] = N''Order.Expired'' THEN 6
                    WHEN a.[Action] = N''Order.TrackingCodeCorrected'' THEN 7 END AS [Kind]) k
                WHERE k.[Kind] IS NOT NULL');
                """);
            migrationBuilder.Sql(
                """
                EXEC(N'UPDATE p SET [GivenUpAt] = a.[At]
                FROM [shop].[OrderPayments] p
                JOIN [platform].[AuditLogs] a ON a.[TenantId] = p.[TenantId] AND a.[EntityId] = p.[Id]
                WHERE a.[Action] = N''OrderPayment.GivenUp'' AND p.[Status] = 3');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OrderEvents",
                schema: "shop");

            migrationBuilder.DropTable(
                name: "OrderReturnLines",
                schema: "shop");

            migrationBuilder.DropTable(
                name: "OrderReturns",
                schema: "shop");

            migrationBuilder.DropIndex(
                name: "IX_OutboxMessages_TenantId_RelatedEntityId",
                schema: "forms",
                table: "OutboxMessages");

            migrationBuilder.DropIndex(
                name: "IX_Orders_TenantId_PaidAt",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Orders_CancelReason",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Orders_Source",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_OrderLines_TenantId_Id",
                schema: "shop",
                table: "OrderLines");

            migrationBuilder.DropColumn(
                name: "RelatedEntityId",
                schema: "forms",
                table: "OutboxMessages");

            migrationBuilder.DropColumn(
                name: "CancelReason",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "Source",
                schema: "shop",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "GivenUpAt",
                schema: "shop",
                table: "OrderPayments");

            migrationBuilder.DropColumn(
                name: "RefundAmountRial",
                schema: "shop",
                table: "OrderPayments");

            migrationBuilder.DropColumn(
                name: "ReviewNote",
                schema: "shop",
                table: "OrderPayments");

            migrationBuilder.DropColumn(
                name: "ReviewedAt",
                schema: "shop",
                table: "OrderPayments");
        }
    }
}
