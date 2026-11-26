using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreBridge.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CostAmountCurrency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "cost_usd",
                schema: "platform",
                table: "info_usage_logs",
                newName: "cost_amount");

            migrationBuilder.RenameColumn(
                name: "monthly_quota_usd",
                schema: "platform",
                table: "cat_tenants",
                newName: "monthly_quota_amount");

            migrationBuilder.AddColumn<string>(
                name: "cost_currency",
                schema: "platform",
                table: "info_usage_logs",
                type: "character varying(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "monthly_quota_currency",
                schema: "platform",
                table: "cat_tenants",
                type: "character varying(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "cost_currency",
                schema: "platform",
                table: "info_usage_logs");

            migrationBuilder.DropColumn(
                name: "monthly_quota_currency",
                schema: "platform",
                table: "cat_tenants");

            migrationBuilder.RenameColumn(
                name: "cost_amount",
                schema: "platform",
                table: "info_usage_logs",
                newName: "cost_usd");

            migrationBuilder.RenameColumn(
                name: "monthly_quota_amount",
                schema: "platform",
                table: "cat_tenants",
                newName: "monthly_quota_usd");
        }
    }
}
