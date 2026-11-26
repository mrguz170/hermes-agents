using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreBridge.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TenantBranding : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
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
