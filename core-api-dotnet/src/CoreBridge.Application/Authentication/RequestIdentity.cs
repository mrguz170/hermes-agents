using CoreBridge.Domain.Enums;

namespace CoreBridge.Application.Authentication;

public sealed record RequestIdentity(ApiKeyRole Role, Guid? TenantId);

public interface IRequestIdentityAccessor
{
    RequestIdentity? Current { get; set; }
}
