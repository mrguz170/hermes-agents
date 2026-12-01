using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreBridge.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OpenRouterUsageExternalKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "external_key",
                schema: "platform",
                table: "info_usage_logs",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_info_usage_logs_tenant_id_source_external_key",
                schema: "platform",
                table: "info_usage_logs",
                columns: new[] { "tenant_id", "source", "external_key" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_info_usage_logs_tenant_id_source_external_key",
                schema: "platform",
                table: "info_usage_logs");

            migrationBuilder.DropColumn(
                name: "external_key",
                schema: "platform",
                table: "info_usage_logs");
        }
    }
}
