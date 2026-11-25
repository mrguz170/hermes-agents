using CoreBridge.Application.Authentication;

namespace CoreBridge.Api.Middleware;

public sealed class RequestIdentityAccessor : IRequestIdentityAccessor
{
    public RequestIdentity? Current { get; set; }
}
