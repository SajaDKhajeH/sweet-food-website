using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orak.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SupportContact : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SupportLink",
                schema: "platform",
                table: "PlatformSettings",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SupportPhone",
                schema: "platform",
                table: "PlatformSettings",
                type: "varchar(11)",
                unicode: false,
                maxLength: 11,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SupportLink",
                schema: "platform",
                table: "PlatformSettings");

            migrationBuilder.DropColumn(
                name: "SupportPhone",
                schema: "platform",
                table: "PlatformSettings");
        }
    }
}
