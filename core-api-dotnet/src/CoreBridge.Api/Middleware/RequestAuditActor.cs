using CoreBridge.Application.Auditing;
using CoreBridge.Application.Authentication;
using CoreBridge.Domain.Enums;

namespace CoreBridge.Api.Middleware;

public sealed class RequestAuditActor(IRequestIdentityAccessor accessor) : IAuditActor
{
    public string Name => accessor.Current?.Audience switch
    {
        ApiKeyAudience.Platform => "owner",
        ApiKeyAudience.TenantPublic => "tenant_agent",
        ApiKeyAudience.TenantInternal => "tenant_admin",
        _ => "sistema"
    };
}
