using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreBridge.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SeedOwnerOperationsPermissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT INTO platform.cat_permissions (id, code, resource, action, scope, description, is_system)
                SELECT gen_random_uuid(), x.code, x.resource, x.action, x.scope, x.description, true
                FROM (VALUES
                    ('platform.booking_funnel.read', 'platform.booking_funnel', 'read', 'Platform', 'Leer funnel operativo de booking'),
                    ('platform.booking_trace.read', 'platform.booking_trace', 'read', 'Platform', 'Leer trazabilidad de booking por folio'),
                    ('platform.tenant_inventory.read', 'platform.tenant_inventory', 'read', 'Platform', 'Leer inventario de tenants')
                ) AS x(code, resource, action, scope, description)
                WHERE NOT EXISTS (SELECT 1 FROM platform.cat_permissions p WHERE p.code = x.code);

                INSERT INTO platform.cat_role_permissions (id, role_id, permission_id)
                SELECT gen_random_uuid(), r.id, p.id
                FROM platform.cat_roles r
                JOIN platform.cat_permissions p ON p.code IN ('platform.booking_funnel.read', 'platform.booking_trace.read', 'platform.tenant_inventory.read')
                WHERE r.code = 'owner_admin'
                  AND NOT EXISTS (SELECT 1 FROM platform.cat_role_permissions rp WHERE rp.role_id = r.id AND rp.permission_id = p.id);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM platform.cat_role_permissions rp
                USING platform.cat_permissions p
                WHERE rp.permission_id = p.id
                  AND p.code IN ('platform.booking_funnel.read', 'platform.booking_trace.read', 'platform.tenant_inventory.read');
                DELETE FROM platform.cat_permissions
                WHERE code IN ('platform.booking_funnel.read', 'platform.booking_trace.read', 'platform.tenant_inventory.read');
                """);
        }
    }
}
