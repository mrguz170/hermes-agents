using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreBridge.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BookingApprovalFlow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "calendar_confirmed_at",
                schema: "tenant",
                table: "info_event_requests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "calendar_event_id",
                schema: "tenant",
                table: "info_event_requests",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "calendar_event_link",
                schema: "tenant",
                table: "info_event_requests",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "decision_notes",
                schema: "tenant",
                table: "info_event_requests",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "event_end_at",
                schema: "tenant",
                table: "info_event_requests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "event_start_at",
                schema: "tenant",
                table: "info_event_requests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "venue_address",
                schema: "tenant",
                table: "info_event_requests",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "venue_name",
                schema: "tenant",
                table: "info_event_requests",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "approval_notes",
                schema: "tenant",
                table: "info_booking_drafts",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "approved_total_mxn",
                schema: "tenant",
                table: "info_booking_drafts",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "event_end_at",
                schema: "tenant",
                table: "info_booking_drafts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "event_start_at",
                schema: "tenant",
                table: "info_booking_drafts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "reviewed_at",
                schema: "tenant",
                table: "info_booking_drafts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "reviewed_by",
                schema: "tenant",
                table: "info_booking_drafts",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "venue_address",
                schema: "tenant",
                table: "info_booking_drafts",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "venue_name",
                schema: "tenant",
                table: "info_booking_drafts",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "calendar_confirmed_at",
                schema: "tenant",
                table: "info_event_requests");

            migrationBuilder.DropColumn(
                name: "calendar_event_id",
                schema: "tenant",
                table: "info_event_requests");

            migrationBuilder.DropColumn(
                name: "calendar_event_link",
                schema: "tenant",
                table: "info_event_requests");

            migrationBuilder.DropColumn(
                name: "decision_notes",
                schema: "tenant",
                table: "info_event_requests");

            migrationBuilder.DropColumn(
                name: "event_end_at",
                schema: "tenant",
                table: "info_event_requests");

            migrationBuilder.DropColumn(
                name: "event_start_at",
                schema: "tenant",
                table: "info_event_requests");

            migrationBuilder.DropColumn(
                name: "venue_address",
                schema: "tenant",
                table: "info_event_requests");

            migrationBuilder.DropColumn(
                name: "venue_name",
                schema: "tenant",
                table: "info_event_requests");

            migrationBuilder.DropColumn(
                name: "approval_notes",
                schema: "tenant",
                table: "info_booking_drafts");

            migrationBuilder.DropColumn(
                name: "approved_total_mxn",
                schema: "tenant",
                table: "info_booking_drafts");

            migrationBuilder.DropColumn(
                name: "event_end_at",
                schema: "tenant",
                table: "info_booking_drafts");

            migrationBuilder.DropColumn(
                name: "event_start_at",
                schema: "tenant",
                table: "info_booking_drafts");

            migrationBuilder.DropColumn(
                name: "reviewed_at",
                schema: "tenant",
                table: "info_booking_drafts");

            migrationBuilder.DropColumn(
                name: "reviewed_by",
                schema: "tenant",
                table: "info_booking_drafts");

            migrationBuilder.DropColumn(
                name: "venue_address",
                schema: "tenant",
                table: "info_booking_drafts");

            migrationBuilder.DropColumn(
                name: "venue_name",
                schema: "tenant",
                table: "info_booking_drafts");
        }
    }
}
