namespace CoreBridge.Application.Authentication;

public interface IPermissionAuthorizer
{
    Task<Guid> RequireTenantPermissionAsync(string permissionCode, CancellationToken cancellationToken);
    Task RequirePlatformPermissionAsync(string permissionCode, CancellationToken cancellationToken);
    void InvalidateRole(Guid roleId);
}
