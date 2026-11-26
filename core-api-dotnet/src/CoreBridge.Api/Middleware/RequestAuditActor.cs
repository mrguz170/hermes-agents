using CoreBridge.Application.Auditing;
using CoreBridge.Application.Authentication;
using CoreBridge.Domain.Enums;

namespace CoreBridge.Api.Middleware;

public sealed class RequestAuditActor(IRequestIdentityAccessor accessor) : IAuditActor
{
    public string Name => accessor.Current?.Role switch
    {
        ApiKeyRole.OwnerAdmin => "owner",
        ApiKeyRole.TenantAgent => "tenant_agent",
        ApiKeyRole.TenantAdmin => "tenant_admin",
        _ => "sistema"
    };
}
