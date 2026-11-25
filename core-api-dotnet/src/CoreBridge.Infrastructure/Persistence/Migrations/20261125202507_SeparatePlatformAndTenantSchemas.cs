using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreBridge.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SeparatePlatformAndTenantSchemas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "platform");

            migrationBuilder.EnsureSchema(
                name: "tenant");

            migrationBuilder.RenameTable(
                name: "info_usage_logs",
                newName: "info_usage_logs",
                newSchema: "platform");

            migrationBuilder.RenameTable(
                name: "info_operations",
                newName: "info_operations",
                newSchema: "tenant");

            migrationBuilder.RenameTable(
                name: "info_event_requests",
                newName: "info_event_requests",
                newSchema: "tenant");

            migrationBuilder.RenameTable(
                name: "info_deployments",
                newName: "info_deployments",
                newSchema: "platform");

            migrationBuilder.RenameTable(
                name: "info_booking_drafts",
                newName: "info_booking_drafts",
                newSchema: "tenant");

            migrationBuilder.RenameTable(
                name: "info_blocked_dates",
                newName: "info_blocked_dates",
                newSchema: "tenant");

            migrationBuilder.RenameTable(
                name: "cat_zone_surcharges",
                newName: "cat_zone_surcharges",
                newSchema: "tenant");

            migrationBuilder.RenameTable(
                name: "cat_tenants",
                newName: "cat_tenants",
                newSchema: "platform");

            migrationBuilder.RenameTable(
                name: "cat_musicians",
                newName: "cat_musicians",
                newSchema: "tenant");

            migrationBuilder.RenameTable(
                name: "cat_event_types",
                newName: "cat_event_types",
                newSchema: "tenant");

            migrationBuilder.RenameTable(
                name: "cat_api_keys",
                newName: "cat_api_keys",
                newSchema: "platform");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "info_usage_logs",
                schema: "platform",
                newName: "info_usage_logs");

            migrationBuilder.RenameTable(
                name: "info_operations",
                schema: "tenant",
                newName: "info_operations");

            migrationBuilder.RenameTable(
                name: "info_event_requests",
                schema: "tenant",
                newName: "info_event_requests");

            migrationBuilder.RenameTable(
                name: "info_deployments",
                schema: "platform",
                newName: "info_deployments");

            migrationBuilder.RenameTable(
                name: "info_booking_drafts",
                schema: "tenant",
                newName: "info_booking_drafts");

            migrationBuilder.RenameTable(
                name: "info_blocked_dates",
                schema: "tenant",
                newName: "info_blocked_dates");

            migrationBuilder.RenameTable(
                name: "cat_zone_surcharges",
                schema: "tenant",
                newName: "cat_zone_surcharges");

            migrationBuilder.RenameTable(
                name: "cat_tenants",
                schema: "platform",
                newName: "cat_tenants");

            migrationBuilder.RenameTable(
                name: "cat_musicians",
                schema: "tenant",
                newName: "cat_musicians");

            migrationBuilder.RenameTable(
                name: "cat_event_types",
                schema: "tenant",
                newName: "cat_event_types");

            migrationBuilder.RenameTable(
                name: "cat_api_keys",
                schema: "platform",
                newName: "cat_api_keys");
        }
    }
}
