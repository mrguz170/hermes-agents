namespace CoreBridge.Application.Rbac;

public sealed record RbacRoleItem(
    Guid Id,
    string Code,
    string Name,
    string Description,
    bool IsSystem,
    IReadOnlyList<string> PermissionCodes);

public sealed record RbacPermissionItem(
    Guid Id,
    string Code,
    string Resource,
    string Action,
    string Scope,
    string Description,
    bool IsSystem);

public sealed record RbacApiKeyItem(
    Guid Id,
    string Prefix,
    string Audience,
    string TenantCode,
    string TenantName,
    string RoleCode);

public sealed record RbacMatrixResult(
    IReadOnlyList<RbacRoleItem> Roles,
    IReadOnlyList<RbacPermissionItem> Permissions,
    IReadOnlyList<RbacApiKeyItem> ApiKeys);

public interface IRbacAdminService
{
    Task<RbacMatrixResult> GetMatrixAsync(CancellationToken cancellationToken);
    Task<RbacRoleItem> CreateCustomRoleAsync(string code, string name, string? description, string reason, CancellationToken cancellationToken);
    Task SetPermissionGrantAsync(string roleCode, string permissionCode, bool granted, string reason, CancellationToken cancellationToken);
    Task AssignApiKeyRoleAsync(Guid apiKeyId, string roleCode, string reason, CancellationToken cancellationToken);
    Task SetRoleActiveAsync(string roleCode, bool isActive, string reason, CancellationToken cancellationToken);
}
