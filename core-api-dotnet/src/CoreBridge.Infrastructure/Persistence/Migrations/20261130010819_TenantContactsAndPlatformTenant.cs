using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreBridge.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TenantContactsAndPlatformTenant : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "brand_accent_color",
                schema: "platform",
                table: "cat_tenants");

            migrationBuilder.DropColumn(
                name: "brand_logo",
                schema: "platform",
                table: "cat_tenants");

            migrationBuilder.AddColumn<string>(
                name: "contact_email",
                schema: "platform",
                table: "cat_tenants",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "contact_name",
                schema: "platform",
                table: "cat_tenants",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "contact_phone",
                schema: "platform",
                table: "cat_tenants",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "contact_email",
                schema: "platform",
                table: "cat_tenants");

            migrationBuilder.DropColumn(
                name: "contact_name",
                schema: "platform",
                table: "cat_tenants");

            migrationBuilder.DropColumn(
                name: "contact_phone",
                schema: "platform",
                table: "cat_tenants");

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
    }
}
