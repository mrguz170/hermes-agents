using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreBridge.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ConfigurableRbac : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "code",
                schema: "platform",
                table: "cat_tenants",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "audience",
                schema: "platform",
                table: "cat_api_keys",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "role_id",
                schema: "platform",
                table: "cat_api_keys",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateTable(
                name: "cat_permissions",
                schema: "platform",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    resource = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    action = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    scope = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, defaultValue: "sistema"),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cat_permissions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "cat_roles",
                schema: "platform",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, defaultValue: "sistema"),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cat_roles", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "cat_role_permissions",
                schema: "platform",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    role_id = table.Column<Guid>(type: "uuid", nullable: false),
                    permission_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, defaultValue: "sistema"),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cat_role_permissions", x => x.id);
                    table.ForeignKey(
                        name: "fk_cat_role_permissions_cat_permissions_permission_id",
                        column: x => x.permission_id,
                        principalSchema: "platform",
                        principalTable: "cat_permissions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_cat_role_permissions_cat_roles_role_id",
                        column: x => x.role_id,
                        principalSchema: "platform",
                        principalTable: "cat_roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "info_rbac_changes",
                schema: "platform",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    change_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    role_id = table.Column<Guid>(type: "uuid", nullable: true),
                    permission_id = table.Column<Guid>(type: "uuid", nullable: true),
                    api_key_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    details = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, defaultValue: "sistema"),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_info_rbac_changes", x => x.id);
                    table.ForeignKey(
                        name: "fk_info_rbac_changes_cat_api_keys_api_key_id",
                        column: x => x.api_key_id,
                        principalSchema: "platform",
                        principalTable: "cat_api_keys",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_info_rbac_changes_cat_permissions_permission_id",
                        column: x => x.permission_id,
                        principalSchema: "platform",
                        principalTable: "cat_permissions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_info_rbac_changes_cat_roles_role_id",
                        column: x => x.role_id,
                        principalSchema: "platform",
                        principalTable: "cat_roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql("""
                INSERT INTO platform.cat_roles (id, code, name, description, is_system)
                VALUES
                    ('10000000-0000-0000-0000-000000000101', 'owner_admin', 'Owner Admin', 'Administrador de plataforma Hermes', true),
                    ('10000000-0000-0000-0000-000000000102', 'tenant_agent', 'Tenant Agent', 'Agente público conversacional del tenant', true),
                    ('10000000-0000-0000-0000-000000000103', 'tenant_admin', 'Tenant Admin', 'Comitiva operativa del tenant', true)
                ON CONFLICT (id) DO NOTHING;

                INSERT INTO platform.cat_permissions (id, code, resource, action, scope, description, is_system)
                SELECT gen_random_uuid(), x.code, x.resource, x.action, x.scope, x.description, true
                FROM (VALUES
                    ('catalog.services.read', 'catalog.services', 'read', 'Tenant', 'Leer catálogo de servicios'),
                    ('catalog.musicians.read', 'catalog.musicians', 'read', 'Tenant', 'Leer integrantes y comitiva'),
                    ('booking.availability.read', 'booking.availability', 'read', 'Tenant', 'Consultar disponibilidad'),
                    ('booking.requests.create', 'booking.requests', 'create', 'Tenant', 'Crear solicitudes de cotización'),
                    ('booking.quotes.accept', 'booking.quotes', 'accept', 'Tenant', 'Aceptar cotizaciones aprobadas'),
                    ('booking.status.read', 'booking.status', 'read', 'Tenant', 'Consultar estado de solicitudes'),
                    ('booking.quotes.pdf.read', 'booking.quotes.pdf', 'read', 'Tenant', 'Descargar PDF de cotizaciones'),
                    ('booking.quotes.review.read', 'booking.quotes.review', 'read', 'Tenant', 'Ver cotizaciones pendientes'),
                    ('booking.quotes.approve', 'booking.quotes', 'approve', 'Tenant', 'Aprobar cotizaciones'),
                    ('booking.quotes.reject', 'booking.quotes', 'reject', 'Tenant', 'Rechazar cotizaciones'),
                    ('booking.calendar.pending.read', 'booking.calendar.pending', 'read', 'Tenant', 'Ver apartados pendientes de Calendar'),
                    ('booking.calendar.confirm', 'booking.calendar', 'confirm', 'Tenant', 'Confirmar apartados en Calendar'),
                    ('booking.calendar.reject', 'booking.calendar', 'reject', 'Tenant', 'Rechazar apartados en Calendar'),
                    ('calendar.agenda.read', 'calendar.agenda', 'read', 'Tenant', 'Leer agenda Calendar'),
                    ('calendar.agenda.create', 'calendar.agenda', 'create', 'Tenant', 'Crear eventos Calendar'),
                    ('calendar.agenda.update', 'calendar.agenda', 'update', 'Tenant', 'Actualizar eventos Calendar'),
                    ('calendar.agenda.delete', 'calendar.agenda', 'delete', 'Tenant', 'Eliminar eventos Calendar'),
                    ('platform.reporting.orders.read', 'platform.reporting.orders', 'read', 'Platform', 'Leer reporte de operaciones'),
                    ('platform.reporting.usage.read', 'platform.reporting.usage', 'read', 'Platform', 'Leer reporte de uso'),
                    ('platform.rbac.read', 'platform.rbac', 'read', 'Platform', 'Leer configuración RBAC'),
                    ('platform.rbac.manage', 'platform.rbac', 'manage', 'Platform', 'Administrar configuración RBAC')
                ) AS x(code, resource, action, scope, description)
                WHERE NOT EXISTS (SELECT 1 FROM platform.cat_permissions p WHERE p.code = x.code);

                INSERT INTO platform.cat_role_permissions (id, role_id, permission_id)
                SELECT gen_random_uuid(), r.id, p.id
                FROM platform.cat_roles r
                JOIN platform.cat_permissions p ON p.code IN (
                    'catalog.services.read', 'catalog.musicians.read', 'booking.availability.read',
                    'booking.requests.create', 'booking.quotes.accept', 'booking.status.read', 'booking.quotes.pdf.read')
                WHERE r.code = 'tenant_agent'
                  AND NOT EXISTS (SELECT 1 FROM platform.cat_role_permissions rp WHERE rp.role_id = r.id AND rp.permission_id = p.id);

                INSERT INTO platform.cat_role_permissions (id, role_id, permission_id)
                SELECT gen_random_uuid(), r.id, p.id
                FROM platform.cat_roles r
                JOIN platform.cat_permissions p ON p.code IN (
                    'booking.status.read', 'booking.quotes.pdf.read', 'booking.quotes.review.read',
                    'booking.quotes.approve', 'booking.quotes.reject', 'booking.calendar.pending.read',
                    'booking.calendar.confirm', 'booking.calendar.reject', 'calendar.agenda.read',
                    'calendar.agenda.create', 'calendar.agenda.update', 'calendar.agenda.delete')
                WHERE r.code = 'tenant_admin'
                  AND NOT EXISTS (SELECT 1 FROM platform.cat_role_permissions rp WHERE rp.role_id = r.id AND rp.permission_id = p.id);

                INSERT INTO platform.cat_role_permissions (id, role_id, permission_id)
                SELECT gen_random_uuid(), r.id, p.id
                FROM platform.cat_roles r
                JOIN platform.cat_permissions p ON p.code IN (
                    'platform.reporting.orders.read', 'platform.reporting.usage.read',
                    'calendar.agenda.read', 'calendar.agenda.create', 'calendar.agenda.update', 'calendar.agenda.delete',
                    'platform.rbac.read', 'platform.rbac.manage')
                WHERE r.code = 'owner_admin'
                  AND NOT EXISTS (SELECT 1 FROM platform.cat_role_permissions rp WHERE rp.role_id = r.id AND rp.permission_id = p.id);

                UPDATE platform.cat_api_keys
                SET audience = 'Platform', role_id = '10000000-0000-0000-0000-000000000101'
                WHERE role = 'OwnerAdmin';

                UPDATE platform.cat_api_keys
                SET audience = 'TenantPublic', role_id = '10000000-0000-0000-0000-000000000102'
                WHERE role = 'TenantAgent';

                UPDATE platform.cat_api_keys
                SET audience = 'TenantInternal', role_id = '10000000-0000-0000-0000-000000000103'
                WHERE role = 'TenantAdmin';

                INSERT INTO platform.cat_tenants (id, name, code, status, monthly_quota_amount, monthly_quota_currency)
                VALUES ('00000000-0000-0000-0000-0000000000ff', 'Hermes Core', 'hermes-core', 'Active', 0, 'USD')
                ON CONFLICT (id) DO UPDATE SET code = COALESCE(cat_tenants.code, EXCLUDED.code);

                ALTER TABLE platform.cat_api_keys ALTER COLUMN audience DROP DEFAULT;
                ALTER TABLE platform.cat_api_keys ALTER COLUMN role_id DROP DEFAULT;
                """);

            migrationBuilder.CreateIndex(
                name: "ix_cat_tenants_code",
                schema: "platform",
                table: "cat_tenants",
                column: "code",
                unique: true,
                filter: "code IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_cat_api_keys_role_id",
                schema: "platform",
                table: "cat_api_keys",
                column: "role_id");

            migrationBuilder.CreateIndex(
                name: "ix_cat_permissions_code",
                schema: "platform",
                table: "cat_permissions",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_cat_role_permissions_permission_id",
                schema: "platform",
                table: "cat_role_permissions",
                column: "permission_id");

            migrationBuilder.CreateIndex(
                name: "ix_cat_role_permissions_role_id_permission_id",
                schema: "platform",
                table: "cat_role_permissions",
                columns: new[] { "role_id", "permission_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_cat_roles_code",
                schema: "platform",
                table: "cat_roles",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_info_rbac_changes_api_key_id",
                schema: "platform",
                table: "info_rbac_changes",
                column: "api_key_id");

            migrationBuilder.CreateIndex(
                name: "ix_info_rbac_changes_created_at",
                schema: "platform",
                table: "info_rbac_changes",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "ix_info_rbac_changes_permission_id",
                schema: "platform",
                table: "info_rbac_changes",
                column: "permission_id");

            migrationBuilder.CreateIndex(
                name: "ix_info_rbac_changes_role_id",
                schema: "platform",
                table: "info_rbac_changes",
                column: "role_id");

            migrationBuilder.AddForeignKey(
                name: "fk_cat_api_keys_roles_role_id",
                schema: "platform",
                table: "cat_api_keys",
                column: "role_id",
                principalSchema: "platform",
                principalTable: "cat_roles",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_cat_api_keys_roles_role_id",
                schema: "platform",
                table: "cat_api_keys");

            migrationBuilder.DropTable(
                name: "cat_role_permissions",
                schema: "platform");

            migrationBuilder.DropTable(
                name: "info_rbac_changes",
                schema: "platform");

            migrationBuilder.DropTable(
                name: "cat_permissions",
                schema: "platform");

            migrationBuilder.DropTable(
                name: "cat_roles",
                schema: "platform");

            migrationBuilder.DropIndex(
                name: "ix_cat_tenants_code",
                schema: "platform",
                table: "cat_tenants");

            migrationBuilder.DropIndex(
                name: "ix_cat_api_keys_role_id",
                schema: "platform",
                table: "cat_api_keys");

            migrationBuilder.DropColumn(
                name: "code",
                schema: "platform",
                table: "cat_tenants");

            migrationBuilder.DropColumn(
                name: "audience",
                schema: "platform",
                table: "cat_api_keys");

            migrationBuilder.DropColumn(
                name: "role_id",
                schema: "platform",
                table: "cat_api_keys");
        }
    }
}
