using CoreBridge.Application.Authentication;
using CoreBridge.Application.Rbac;
using CoreBridge.Domain;
using CoreBridge.Domain.Entities;
using CoreBridge.Domain.Enums;
using CoreBridge.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CoreBridge.Infrastructure.Rbac;

public sealed class RbacAdminService(
    CoreBridgeDbContext dbContext,
    IPermissionAuthorizer permissionAuthorizer,
    TimeProvider timeProvider) : IRbacAdminService
{
    private const string ManagePermissionCode = "platform.rbac.manage";

    public async Task<RbacMatrixResult> GetMatrixAsync(CancellationToken cancellationToken)
    {
        await permissionAuthorizer.RequirePlatformPermissionAsync("platform.rbac.read", cancellationToken);
        var roleEntities = await dbContext.Roles.AsNoTracking()
            .OrderBy(x => x.Code)
            .ToListAsync(cancellationToken);
        var grants = await dbContext.RolePermissions.AsNoTracking()
            .Select(x => new { x.RoleId, PermissionCode = x.Permission!.Code })
            .ToListAsync(cancellationToken);
        var roles = roleEntities.Select(x => new RbacRoleItem(
                x.Id,
                x.Code,
                x.Name,
                x.Description,
                x.IsSystem,
                grants.Where(g => g.RoleId == x.Id).Select(g => g.PermissionCode).OrderBy(code => code).ToList()))
            .ToList();
        var permissions = await dbContext.Permissions.AsNoTracking()
            .OrderBy(x => x.Code)
            .Select(x => new RbacPermissionItem(x.Id, x.Code, x.Resource, x.Action, x.Scope.ToString(), x.Description, x.IsSystem))
            .ToListAsync(cancellationToken);
        var keys = await dbContext.ApiKeys.AsNoTracking()
            .OrderBy(x => x.Prefix)
            .Select(x => new RbacApiKeyItem(
                x.Id,
                x.Prefix,
                x.Audience.ToString(),
                x.Tenant != null ? x.Tenant.Code ?? string.Empty : string.Empty,
                x.Tenant != null ? x.Tenant.Name : string.Empty,
                x.RoleDefinition != null ? x.RoleDefinition.Code : string.Empty))
            .ToListAsync(cancellationToken);
        return new RbacMatrixResult(roles, permissions, keys);
    }

    public async Task<RbacRoleItem> CreateCustomRoleAsync(string code, string name, string? description, string reason, CancellationToken cancellationToken)
    {
        await permissionAuthorizer.RequirePlatformPermissionAsync(ManagePermissionCode, cancellationToken);
        var normalizedCode = NormalizeCode(code, "rol");
        RequireReason(reason);
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("El nombre del rol es obligatorio.");
        if (await dbContext.Roles.IgnoreQueryFilters().AnyAsync(x => x.Code == normalizedCode, cancellationToken))
            throw new ArgumentException($"Ya existe un rol con código '{normalizedCode}'.");

        var role = new Role
        {
            Id = Guid.NewGuid(),
            Code = normalizedCode,
            Name = name.Trim(),
            Description = description?.Trim() ?? string.Empty,
            IsSystem = false
        };
        dbContext.Roles.Add(role);
        AddAudit("role_created", role.Id, null, null, reason, $"Rol custom '{normalizedCode}' creado.");
        await dbContext.SaveChangesAsync(cancellationToken);
        return new RbacRoleItem(role.Id, role.Code, role.Name, role.Description, role.IsSystem, []);
    }

    public async Task SetPermissionGrantAsync(string roleCode, string permissionCode, bool granted, string reason, CancellationToken cancellationToken)
    {
        await permissionAuthorizer.RequirePlatformPermissionAsync(ManagePermissionCode, cancellationToken);
        RequireReason(reason);
        var normalizedRoleCode = NormalizeCode(roleCode, "rol");
        var normalizedPermissionCode = NormalizeCode(permissionCode, "permiso");
        var role = await dbContext.Roles.SingleOrDefaultAsync(x => x.Code == normalizedRoleCode, cancellationToken)
            ?? throw new ArgumentException($"No existe el rol '{normalizedRoleCode}'.");
        var permission = await dbContext.Permissions.SingleOrDefaultAsync(x => x.Code == normalizedPermissionCode, cancellationToken)
            ?? throw new ArgumentException($"No existe el permiso '{normalizedPermissionCode}'.");

        if (!granted && normalizedPermissionCode == ManagePermissionCode)
            await EnsureRbacManagerRemainsExcludingRoleAsync(role.Id, cancellationToken);

        var existing = await dbContext.RolePermissions.IgnoreQueryFilters()
            .SingleOrDefaultAsync(x => x.RoleId == role.Id && x.PermissionId == permission.Id, cancellationToken);
        if (existing is null && granted)
        {
            existing = new RolePermission { Id = Guid.NewGuid(), RoleId = role.Id, PermissionId = permission.Id };
            dbContext.RolePermissions.Add(existing);
        }
        else if (existing is not null && existing.IsActive != granted)
        {
            existing.IsActive = granted;
        }

        AddAudit(granted ? "permission_granted" : "permission_revoked", role.Id, permission.Id, null, reason,
            $"{normalizedPermissionCode} {(granted ? "otorgado a" : "revocado de")} {normalizedRoleCode}.");
        await dbContext.SaveChangesAsync(cancellationToken);
        permissionAuthorizer.InvalidateRole(role.Id);
    }

    public async Task AssignApiKeyRoleAsync(Guid apiKeyId, string roleCode, string reason, CancellationToken cancellationToken)
    {
        await permissionAuthorizer.RequirePlatformPermissionAsync(ManagePermissionCode, cancellationToken);
        RequireReason(reason);
        var normalizedRoleCode = NormalizeCode(roleCode, "rol");
        var key = await dbContext.ApiKeys.SingleOrDefaultAsync(x => x.Id == apiKeyId, cancellationToken)
            ?? throw new ArgumentException("No existe la API key indicada.");
        var role = await dbContext.Roles.SingleOrDefaultAsync(x => x.Code == normalizedRoleCode, cancellationToken)
            ?? throw new ArgumentException($"No existe el rol '{normalizedRoleCode}'.");

        if (key.RoleId != role.Id)
        {
            if (key.Audience == ApiKeyAudience.Platform && key.TenantId == PlatformIds.PlatformTenantId)
                await EnsureRbacManagerRemainsAfterAssignmentAsync(key, role.Id, cancellationToken);
            key.RoleId = role.Id;
            key.Role = role.Code switch
            {
                SystemRoles.OwnerAdminCode => ApiKeyRole.OwnerAdmin,
                SystemRoles.TenantAgentCode => ApiKeyRole.TenantAgent,
                SystemRoles.TenantAdminCode => ApiKeyRole.TenantAdmin,
                _ => key.Role
            };
        }

        AddAudit("api_key_role_assigned", role.Id, null, key.Id, reason,
            $"API key {key.Prefix} asignada al rol {normalizedRoleCode}.");
        await dbContext.SaveChangesAsync(cancellationToken);
        permissionAuthorizer.InvalidateRole(role.Id);
    }

    public async Task SetRoleActiveAsync(string roleCode, bool isActive, string reason, CancellationToken cancellationToken)
    {
        await permissionAuthorizer.RequirePlatformPermissionAsync(ManagePermissionCode, cancellationToken);
        RequireReason(reason);
        var normalizedRoleCode = NormalizeCode(roleCode, "rol");
        if (normalizedRoleCode == SystemRoles.OwnerAdminCode && !isActive)
            throw new ArgumentException("No se puede desactivar owner_admin.");

        var role = await dbContext.Roles.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Code == normalizedRoleCode, cancellationToken)
            ?? throw new ArgumentException($"No existe el rol '{normalizedRoleCode}'.");
        if (!isActive)
            await EnsureRbacManagerRemainsExcludingRoleAsync(role.Id, cancellationToken);
        role.IsActive = isActive;
        AddAudit(isActive ? "role_activated" : "role_deactivated", role.Id, null, null, reason,
            $"Rol {normalizedRoleCode} {(isActive ? "reactivado" : "desactivado")}.");
        await dbContext.SaveChangesAsync(cancellationToken);
        permissionAuthorizer.InvalidateRole(role.Id);
    }

    private async Task EnsureRbacManagerRemainsExcludingRoleAsync(Guid excludedRoleId, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var platformKeys = await dbContext.ApiKeys.AsNoTracking()
            .Where(x => x.Audience == ApiKeyAudience.Platform && x.TenantId == PlatformIds.PlatformTenantId && x.RevokedAt == null && (x.ExpiresAt == null || x.ExpiresAt > now))
            .ToListAsync(cancellationToken);
        foreach (var key in platformKeys.Where(x => x.RoleId != excludedRoleId))
        {
            var canManage = await dbContext.RolePermissions.AsNoTracking()
                .AnyAsync(x => x.RoleId == key.RoleId && x.Permission!.Code == ManagePermissionCode, cancellationToken);
            if (canManage)
                return;
        }
        throw new ArgumentException("La operación dejaría al sistema sin una API key owner con platform.rbac.manage.");
    }

    private async Task EnsureRbacManagerRemainsAfterAssignmentAsync(ApiKey key, Guid newRoleId, CancellationToken cancellationToken)
    {
        var currentRoleCanManage = await dbContext.RolePermissions.AsNoTracking()
            .AnyAsync(x => x.RoleId == key.RoleId && x.Permission!.Code == ManagePermissionCode, cancellationToken);
        if (!currentRoleCanManage)
            return;
        var newRoleCanManage = await dbContext.RolePermissions.AsNoTracking()
            .AnyAsync(x => x.RoleId == newRoleId && x.Permission!.Code == ManagePermissionCode, cancellationToken);
        if (newRoleCanManage)
            return;

        var now = timeProvider.GetUtcNow();
        var otherKeys = await dbContext.ApiKeys.AsNoTracking()
            .Where(x => x.Id != key.Id && x.Audience == ApiKeyAudience.Platform && x.TenantId == PlatformIds.PlatformTenantId && x.RevokedAt == null && (x.ExpiresAt == null || x.ExpiresAt > now))
            .ToListAsync(cancellationToken);
        foreach (var otherKey in otherKeys)
        {
            var canManage = await dbContext.RolePermissions.AsNoTracking()
                .AnyAsync(x => x.RoleId == otherKey.RoleId && x.Permission!.Code == ManagePermissionCode, cancellationToken);
            if (canManage)
                return;
        }
        throw new ArgumentException("La operación dejaría al sistema sin una API key owner con platform.rbac.manage.");
    }

    private void AddAudit(string changeType, Guid? roleId, Guid? permissionId, Guid? apiKeyId, string reason, string details) =>
        dbContext.RbacChanges.Add(new RbacChange
        {
            Id = Guid.NewGuid(),
            ChangeType = changeType,
            RoleId = roleId,
            PermissionId = permissionId,
            ApiKeyId = apiKeyId,
            Reason = reason.Trim(),
            Details = details
        });

    private static string NormalizeCode(string value, string kind)
    {
        var normalized = value.Trim().ToLowerInvariant();
        if (!System.Text.RegularExpressions.Regex.IsMatch(normalized, "^[a-z][a-z0-9_.-]{1,99}$"))
            throw new ArgumentException($"El código de {kind} debe usar minúsculas, números, guiones, puntos o guiones bajos.");
        return normalized;
    }

    private static void RequireReason(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 5)
            throw new ArgumentException("Debe proporcionarse un motivo de al menos 5 caracteres.");
    }
}
