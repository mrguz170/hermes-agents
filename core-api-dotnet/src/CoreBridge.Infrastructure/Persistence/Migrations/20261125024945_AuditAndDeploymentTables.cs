using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreBridge.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AuditAndDeploymentTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ApiKeys_Tenants_TenantId",
                table: "ApiKeys");

            migrationBuilder.DropForeignKey(
                name: "FK_Operations_Tenants_TenantId",
                table: "Operations");

            migrationBuilder.DropForeignKey(
                name: "FK_UsageLogs_Tenants_TenantId",
                table: "UsageLogs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_UsageLogs",
                table: "UsageLogs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Tenants",
                table: "Tenants");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Operations",
                table: "Operations");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ApiKeys",
                table: "ApiKeys");

            migrationBuilder.RenameTable(
                name: "UsageLogs",
                newName: "info_usage_logs");

            migrationBuilder.RenameTable(
                name: "Tenants",
                newName: "cat_tenants");

            migrationBuilder.RenameTable(
                name: "Operations",
                newName: "info_operations");

            migrationBuilder.RenameTable(
                name: "ApiKeys",
                newName: "cat_api_keys");

            migrationBuilder.RenameColumn(
                name: "Source",
                table: "info_usage_logs",
                newName: "source");

            migrationBuilder.RenameColumn(
                name: "Model",
                table: "info_usage_logs",
                newName: "model");

            migrationBuilder.RenameColumn(
                name: "Id",
                table: "info_usage_logs",
                newName: "id");

            migrationBuilder.RenameColumn(
                name: "TenantId",
                table: "info_usage_logs",
                newName: "tenant_id");

            migrationBuilder.RenameColumn(
                name: "OutputTokens",
                table: "info_usage_logs",
                newName: "output_tokens");

            migrationBuilder.RenameColumn(
                name: "OccurredAt",
                table: "info_usage_logs",
                newName: "occurred_at");

            migrationBuilder.RenameColumn(
                name: "IsSynthetic",
                table: "info_usage_logs",
                newName: "is_synthetic");

            migrationBuilder.RenameColumn(
                name: "InputTokens",
                table: "info_usage_logs",
                newName: "input_tokens");

            migrationBuilder.RenameColumn(
                name: "CostUsd",
                table: "info_usage_logs",
                newName: "cost_usd");

            migrationBuilder.RenameIndex(
                name: "IX_UsageLogs_TenantId_OccurredAt",
                table: "info_usage_logs",
                newName: "ix_info_usage_logs_tenant_id_occurred_at");

            migrationBuilder.RenameColumn(
                name: "Status",
                table: "cat_tenants",
                newName: "status");

            migrationBuilder.RenameColumn(
                name: "Name",
                table: "cat_tenants",
                newName: "name");

            migrationBuilder.RenameColumn(
                name: "Id",
                table: "cat_tenants",
                newName: "id");

            migrationBuilder.RenameColumn(
                name: "MonthlyQuotaUsd",
                table: "cat_tenants",
                newName: "monthly_quota_usd");

            migrationBuilder.RenameColumn(
                name: "Type",
                table: "info_operations",
                newName: "type");

            migrationBuilder.RenameColumn(
                name: "Status",
                table: "info_operations",
                newName: "status");

            migrationBuilder.RenameColumn(
                name: "Id",
                table: "info_operations",
                newName: "id");

            migrationBuilder.RenameColumn(
                name: "TotalUsd",
                table: "info_operations",
                newName: "total_usd");

            migrationBuilder.RenameColumn(
                name: "TenantId",
                table: "info_operations",
                newName: "tenant_id");

            migrationBuilder.RenameColumn(
                name: "OccurredAt",
                table: "info_operations",
                newName: "occurred_at");

            migrationBuilder.RenameColumn(
                name: "IsSynthetic",
                table: "info_operations",
                newName: "is_synthetic");

            migrationBuilder.RenameIndex(
                name: "IX_Operations_TenantId_OccurredAt",
                table: "info_operations",
                newName: "ix_info_operations_tenant_id_occurred_at");

            migrationBuilder.RenameColumn(
                name: "Role",
                table: "cat_api_keys",
                newName: "role");

            migrationBuilder.RenameColumn(
                name: "Prefix",
                table: "cat_api_keys",
                newName: "prefix");

            migrationBuilder.RenameColumn(
                name: "Id",
                table: "cat_api_keys",
                newName: "id");

            migrationBuilder.RenameColumn(
                name: "TenantId",
                table: "cat_api_keys",
                newName: "tenant_id");

            migrationBuilder.RenameColumn(
                name: "RevokedAt",
                table: "cat_api_keys",
                newName: "revoked_at");

            migrationBuilder.RenameColumn(
                name: "KeyHash",
                table: "cat_api_keys",
                newName: "key_hash");

            migrationBuilder.RenameColumn(
                name: "ExpiresAt",
                table: "cat_api_keys",
                newName: "expires_at");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                table: "cat_api_keys",
                newName: "created_at");

            migrationBuilder.RenameIndex(
                name: "IX_ApiKeys_TenantId",
                table: "cat_api_keys",
                newName: "ix_cat_api_keys_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_ApiKeys_KeyHash",
                table: "cat_api_keys",
                newName: "ix_cat_api_keys_key_hash");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at",
                table: "info_usage_logs",
                type: "timestamp with time zone",
                nullable: false,
                defaultValueSql: "now()");

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "info_usage_logs",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "sistema");

            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                table: "info_usage_logs",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at",
                table: "info_usage_logs",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "updated_by",
                table: "info_usage_logs",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at",
                table: "cat_tenants",
                type: "timestamp with time zone",
                nullable: false,
                defaultValueSql: "now()");

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "cat_tenants",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "sistema");

            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                table: "cat_tenants",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at",
                table: "cat_tenants",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "updated_by",
                table: "cat_tenants",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at",
                table: "info_operations",
                type: "timestamp with time zone",
                nullable: false,
                defaultValueSql: "now()");

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "info_operations",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "sistema");

            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                table: "info_operations",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at",
                table: "info_operations",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "updated_by",
                table: "info_operations",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "created_at",
                table: "cat_api_keys",
                type: "timestamp with time zone",
                nullable: false,
                defaultValueSql: "now()",
                oldClrType: typeof(DateTimeOffset),
                oldType: "timestamp with time zone");

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "cat_api_keys",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "sistema");

            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                table: "cat_api_keys",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at",
                table: "cat_api_keys",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "updated_by",
                table: "cat_api_keys",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddPrimaryKey(
                name: "pk_info_usage_logs",
                table: "info_usage_logs",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_cat_tenants",
                table: "cat_tenants",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_info_operations",
                table: "info_operations",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "pk_cat_api_keys",
                table: "cat_api_keys",
                column: "id");

            migrationBuilder.CreateTable(
                name: "info_deployments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    hostname = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    environment = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    app_version = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, defaultValue: "sistema"),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_info_deployments", x => x.id);
                });

            migrationBuilder.AddForeignKey(
                name: "fk_cat_api_keys_cat_tenants_tenant_id",
                table: "cat_api_keys",
                column: "tenant_id",
                principalTable: "cat_tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_info_operations_cat_tenants_tenant_id",
                table: "info_operations",
                column: "tenant_id",
                principalTable: "cat_tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_info_usage_logs_cat_tenants_tenant_id",
                table: "info_usage_logs",
                column: "tenant_id",
                principalTable: "cat_tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_cat_api_keys_cat_tenants_tenant_id",
                table: "cat_api_keys");

            migrationBuilder.DropForeignKey(
                name: "fk_info_operations_cat_tenants_tenant_id",
                table: "info_operations");

            migrationBuilder.DropForeignKey(
                name: "fk_info_usage_logs_cat_tenants_tenant_id",
                table: "info_usage_logs");

            migrationBuilder.DropTable(
                name: "info_deployments");

            migrationBuilder.DropPrimaryKey(
                name: "pk_info_usage_logs",
                table: "info_usage_logs");

            migrationBuilder.DropPrimaryKey(
                name: "pk_info_operations",
                table: "info_operations");

            migrationBuilder.DropPrimaryKey(
                name: "pk_cat_tenants",
                table: "cat_tenants");

            migrationBuilder.DropPrimaryKey(
                name: "pk_cat_api_keys",
                table: "cat_api_keys");

            migrationBuilder.DropColumn(
                name: "created_at",
                table: "info_usage_logs");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "info_usage_logs");

            migrationBuilder.DropColumn(
                name: "is_active",
                table: "info_usage_logs");

            migrationBuilder.DropColumn(
                name: "updated_at",
                table: "info_usage_logs");

            migrationBuilder.DropColumn(
                name: "updated_by",
                table: "info_usage_logs");

            migrationBuilder.DropColumn(
                name: "created_at",
                table: "info_operations");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "info_operations");

            migrationBuilder.DropColumn(
                name: "is_active",
                table: "info_operations");

            migrationBuilder.DropColumn(
                name: "updated_at",
                table: "info_operations");

            migrationBuilder.DropColumn(
                name: "updated_by",
                table: "info_operations");

            migrationBuilder.DropColumn(
                name: "created_at",
                table: "cat_tenants");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "cat_tenants");

            migrationBuilder.DropColumn(
                name: "is_active",
                table: "cat_tenants");

            migrationBuilder.DropColumn(
                name: "updated_at",
                table: "cat_tenants");

            migrationBuilder.DropColumn(
                name: "updated_by",
                table: "cat_tenants");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "cat_api_keys");

            migrationBuilder.DropColumn(
                name: "is_active",
                table: "cat_api_keys");

            migrationBuilder.DropColumn(
                name: "updated_at",
                table: "cat_api_keys");

            migrationBuilder.DropColumn(
                name: "updated_by",
                table: "cat_api_keys");

            migrationBuilder.RenameTable(
                name: "info_usage_logs",
                newName: "UsageLogs");

            migrationBuilder.RenameTable(
                name: "info_operations",
                newName: "Operations");

            migrationBuilder.RenameTable(
                name: "cat_tenants",
                newName: "Tenants");

            migrationBuilder.RenameTable(
                name: "cat_api_keys",
                newName: "ApiKeys");

            migrationBuilder.RenameColumn(
                name: "source",
                table: "UsageLogs",
                newName: "Source");

            migrationBuilder.RenameColumn(
                name: "model",
                table: "UsageLogs",
                newName: "Model");

            migrationBuilder.RenameColumn(
                name: "id",
                table: "UsageLogs",
                newName: "Id");

            migrationBuilder.RenameColumn(
                name: "tenant_id",
                table: "UsageLogs",
                newName: "TenantId");

            migrationBuilder.RenameColumn(
                name: "output_tokens",
                table: "UsageLogs",
                newName: "OutputTokens");

            migrationBuilder.RenameColumn(
                name: "occurred_at",
                table: "UsageLogs",
                newName: "OccurredAt");

            migrationBuilder.RenameColumn(
                name: "is_synthetic",
                table: "UsageLogs",
                newName: "IsSynthetic");

            migrationBuilder.RenameColumn(
                name: "input_tokens",
                table: "UsageLogs",
                newName: "InputTokens");

            migrationBuilder.RenameColumn(
                name: "cost_usd",
                table: "UsageLogs",
                newName: "CostUsd");

            migrationBuilder.RenameIndex(
                name: "ix_info_usage_logs_tenant_id_occurred_at",
                table: "UsageLogs",
                newName: "IX_UsageLogs_TenantId_OccurredAt");

            migrationBuilder.RenameColumn(
                name: "type",
                table: "Operations",
                newName: "Type");

            migrationBuilder.RenameColumn(
                name: "status",
                table: "Operations",
                newName: "Status");

            migrationBuilder.RenameColumn(
                name: "id",
                table: "Operations",
                newName: "Id");

            migrationBuilder.RenameColumn(
                name: "total_usd",
                table: "Operations",
                newName: "TotalUsd");

            migrationBuilder.RenameColumn(
                name: "tenant_id",
                table: "Operations",
                newName: "TenantId");

            migrationBuilder.RenameColumn(
                name: "occurred_at",
                table: "Operations",
                newName: "OccurredAt");

            migrationBuilder.RenameColumn(
                name: "is_synthetic",
                table: "Operations",
                newName: "IsSynthetic");

            migrationBuilder.RenameIndex(
                name: "ix_info_operations_tenant_id_occurred_at",
                table: "Operations",
                newName: "IX_Operations_TenantId_OccurredAt");

            migrationBuilder.RenameColumn(
                name: "status",
                table: "Tenants",
                newName: "Status");

            migrationBuilder.RenameColumn(
                name: "name",
                table: "Tenants",
                newName: "Name");

            migrationBuilder.RenameColumn(
                name: "id",
                table: "Tenants",
                newName: "Id");

            migrationBuilder.RenameColumn(
                name: "monthly_quota_usd",
                table: "Tenants",
                newName: "MonthlyQuotaUsd");

            migrationBuilder.RenameColumn(
                name: "role",
                table: "ApiKeys",
                newName: "Role");

            migrationBuilder.RenameColumn(
                name: "prefix",
                table: "ApiKeys",
                newName: "Prefix");

            migrationBuilder.RenameColumn(
                name: "id",
                table: "ApiKeys",
                newName: "Id");

            migrationBuilder.RenameColumn(
                name: "tenant_id",
                table: "ApiKeys",
                newName: "TenantId");

            migrationBuilder.RenameColumn(
                name: "revoked_at",
                table: "ApiKeys",
                newName: "RevokedAt");

            migrationBuilder.RenameColumn(
                name: "key_hash",
                table: "ApiKeys",
                newName: "KeyHash");

            migrationBuilder.RenameColumn(
                name: "expires_at",
                table: "ApiKeys",
                newName: "ExpiresAt");

            migrationBuilder.RenameColumn(
                name: "created_at",
                table: "ApiKeys",
                newName: "CreatedAt");

            migrationBuilder.RenameIndex(
                name: "ix_cat_api_keys_tenant_id",
                table: "ApiKeys",
                newName: "IX_ApiKeys_TenantId");

            migrationBuilder.RenameIndex(
                name: "ix_cat_api_keys_key_hash",
                table: "ApiKeys",
                newName: "IX_ApiKeys_KeyHash");

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "CreatedAt",
                table: "ApiKeys",
                type: "timestamp with time zone",
                nullable: false,
                oldClrType: typeof(DateTimeOffset),
                oldType: "timestamp with time zone",
                oldDefaultValueSql: "now()");

            migrationBuilder.AddPrimaryKey(
                name: "PK_UsageLogs",
                table: "UsageLogs",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Operations",
                table: "Operations",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Tenants",
                table: "Tenants",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ApiKeys",
                table: "ApiKeys",
                column: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_ApiKeys_Tenants_TenantId",
                table: "ApiKeys",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Operations_Tenants_TenantId",
                table: "Operations",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_UsageLogs_Tenants_TenantId",
                table: "UsageLogs",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
