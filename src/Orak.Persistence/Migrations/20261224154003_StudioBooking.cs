using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orak.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class StudioBooking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsBookingFromSystem",
                schema: "studio",
                table: "StudioSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "SystemBookingAddress",
                schema: "studio",
                table: "StudioSettings",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsBookingFromSystem",
                schema: "studio",
                table: "StudioSettings");

            migrationBuilder.DropColumn(
                name: "SystemBookingAddress",
                schema: "studio",
                table: "StudioSettings");
        }
    }
}
