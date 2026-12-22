using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orak.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SiteLogo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "LogoMediaId",
                schema: "content",
                table: "SiteSettings",
                type: "uniqueidentifier",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LogoMediaId",
                schema: "content",
                table: "SiteSettings");
        }
    }
}
