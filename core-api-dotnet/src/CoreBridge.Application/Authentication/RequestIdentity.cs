using CoreBridge.Domain.Enums;

namespace CoreBridge.Application.Authentication;

public sealed record RequestIdentity(
    Guid ApiKeyId,
    Guid RoleId,
    string RoleCode,
    ApiKeyAudience Audience,
    Guid? TenantId);

public interface IRequestIdentityAccessor
{
    RequestIdentity? Current { get; set; }
}
