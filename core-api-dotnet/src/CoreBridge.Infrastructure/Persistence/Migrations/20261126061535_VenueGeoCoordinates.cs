using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreBridge.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class VenueGeoCoordinates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "latitude",
                schema: "tenant",
                table: "info_event_requests",
                type: "numeric(10,7)",
                precision: 10,
                scale: 7,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "longitude",
                schema: "tenant",
                table: "info_event_requests",
                type: "numeric(10,7)",
                precision: 10,
                scale: 7,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "latitude",
                schema: "tenant",
                table: "info_booking_drafts",
                type: "numeric(10,7)",
                precision: 10,
                scale: 7,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "longitude",
                schema: "tenant",
                table: "info_booking_drafts",
                type: "numeric(10,7)",
                precision: 10,
                scale: 7,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "latitude",
                schema: "tenant",
                table: "info_event_requests");

            migrationBuilder.DropColumn(
                name: "longitude",
                schema: "tenant",
                table: "info_event_requests");

            migrationBuilder.DropColumn(
                name: "latitude",
                schema: "tenant",
                table: "info_booking_drafts");

            migrationBuilder.DropColumn(
                name: "longitude",
                schema: "tenant",
                table: "info_booking_drafts");
        }
    }
}
