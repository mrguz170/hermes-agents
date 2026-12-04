using System.Collections.Concurrent;
using CoreBridge.Application.Authentication;
using CoreBridge.Domain;
using CoreBridge.Domain.Enums;
using CoreBridge.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CoreBridge.Infrastructure.Authentication;

public sealed class PermissionAuthorizer(
    CoreBridgeDbContext dbContext,
    IRequestIdentityAccessor identityAccessor) : IPermissionAuthorizer
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(30);
    private static readonly ConcurrentDictionary<Guid, CacheEntry> RolePermissionCache = new();

    public async Task<Guid> RequireTenantPermissionAsync(string permissionCode, CancellationToken cancellationToken)
    {
        var identity = RequireIdentity();
        if (identity.TenantId is null)
            throw Unauthorized(permissionCode);
        await RequirePermissionAsync(identity, permissionCode, PermissionScope.Tenant, cancellationToken);
        return identity.TenantId.Value;
    }

    public async Task RequirePlatformPermissionAsync(string permissionCode, CancellationToken cancellationToken)
    {
        var identity = RequireIdentity();
        if (identity.Audience != ApiKeyAudience.Platform || identity.TenantId != PlatformIds.PlatformTenantId)
            throw Unauthorized(permissionCode);
        await RequirePermissionAsync(identity, permissionCode, PermissionScope.Platform, cancellationToken);
    }

    public void InvalidateRole(Guid roleId) => RolePermissionCache.TryRemove(roleId, out _);

    private async Task RequirePermissionAsync(RequestIdentity identity, string permissionCode, PermissionScope expectedScope, CancellationToken cancellationToken)
    {
        var permission = await dbContext.Permissions.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Code == permissionCode, cancellationToken);
        if (permission is null || permission.Scope != expectedScope)
            throw Unauthorized(permissionCode);

        var grants = await GetRolePermissionsAsync(identity.RoleId, cancellationToken);
        if (!grants.Contains(permissionCode))
            throw Unauthorized(permissionCode);
    }

    private async Task<HashSet<string>> GetRolePermissionsAsync(Guid roleId, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        if (RolePermissionCache.TryGetValue(roleId, out var cached) && cached.ExpiresAt > now)
            return cached.PermissionCodes;

        var permissions = await dbContext.RolePermissions.AsNoTracking()
            .Where(x => x.RoleId == roleId)
            .Select(x => x.Permission!.Code)
            .ToListAsync(cancellationToken);
        var codes = permissions.ToHashSet(StringComparer.Ordinal);
        RolePermissionCache[roleId] = new CacheEntry(codes, now.Add(CacheTtl));
        return codes;
    }

    private RequestIdentity RequireIdentity() =>
        identityAccessor.Current ?? throw new UnauthorizedAccessException("Authenticated identity required.");

    private static UnauthorizedAccessException Unauthorized(string permissionCode) =>
        new($"Permission required: {permissionCode}.");

    private sealed record CacheEntry(HashSet<string> PermissionCodes, DateTimeOffset ExpiresAt);
}
