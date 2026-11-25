namespace CoreBridge.Application.Authentication;

public sealed record AuthenticationResult(RequestIdentity? Identity, string? Error)
{
    public static AuthenticationResult Success(RequestIdentity identity) => new(identity, null);
    public static AuthenticationResult Failed(string error) => new(null, error);
}

public interface IApiKeyAuthenticator
{
    Task<AuthenticationResult> AuthenticateAsync(string apiKey, CancellationToken cancellationToken);
}
