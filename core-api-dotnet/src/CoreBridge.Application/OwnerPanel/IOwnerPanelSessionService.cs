using CoreBridge.Domain.Entities;

namespace CoreBridge.Application.OwnerPanel;

public sealed record OwnerSessionResult(
    string SessionToken,
    string CsrfToken,
    DateTimeOffset ExpiresAt,
    string Prefix,
    string RoleCode);

public sealed record OwnerLoginResult(bool Success, string Error, OwnerSessionResult? Session)
{
    public static OwnerLoginResult Failed(string error) => new(false, error, null);
    public static OwnerLoginResult Ok(OwnerSessionResult session) => new(true, string.Empty, session);
}

public interface IOwnerPanelSessionService
{
    Task<OwnerLoginResult> CreateSessionAsync(string rawApiKey, CancellationToken cancellationToken);
    Task<OwnerPanelSession?> ResolveAsync(string sessionToken, CancellationToken cancellationToken);
    Task<string?> RefreshCsrfAsync(string sessionToken, CancellationToken cancellationToken);
    Task RevokeAsync(string sessionToken, CancellationToken cancellationToken);
}
