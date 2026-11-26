using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreBridge.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AttendanceEstimate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "attendance_estimate",
                schema: "tenant",
                table: "info_event_requests",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "attendance_estimate",
                schema: "tenant",
                table: "info_booking_drafts",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "brand_accent_color",
                schema: "platform",
                table: "cat_tenants",
                type: "character varying(9)",
                maxLength: 9,
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "brand_logo",
                schema: "platform",
                table: "cat_tenants",
                type: "bytea",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "attendance_estimate",
                schema: "tenant",
                table: "info_event_requests");

            migrationBuilder.DropColumn(
                name: "attendance_estimate",
                schema: "tenant",
                table: "info_booking_drafts");

            migrationBuilder.DropColumn(
                name: "brand_accent_color",
                schema: "platform",
                table: "cat_tenants");

            migrationBuilder.DropColumn(
                name: "brand_logo",
                schema: "platform",
                table: "cat_tenants");
        }
    }
}
