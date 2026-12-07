using System.Security.Cryptography;
using CoreBridge.Application.Authentication;
using CoreBridge.Application.OwnerPanel;
using CoreBridge.Domain.Entities;
using CoreBridge.Infrastructure.Authentication;
using CoreBridge.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CoreBridge.Infrastructure.OwnerPanel;

public sealed class OwnerPanelSessionService(
    CoreBridgeDbContext dbContext,
    IApiKeyAuthenticator authenticator,
    IPermissionAuthorizer permissionAuthorizer,
    IRequestIdentityAccessor identityAccessor,
    OwnerPanelOptions options,
    TimeProvider timeProvider) : IOwnerPanelSessionService
{
    private const string ReadPermissionCode = "platform.rbac.read";

    public async Task<OwnerLoginResult> CreateSessionAsync(string rawApiKey, CancellationToken cancellationToken)
    {
        var auth = await authenticator.AuthenticateAsync(rawApiKey, cancellationToken);
        if (auth.Identity is null)
            return OwnerLoginResult.Failed(auth.Error ?? "invalid_api_key");

        identityAccessor.Current = auth.Identity;
        try
        {
            await permissionAuthorizer.RequirePlatformPermissionAsync(ReadPermissionCode, cancellationToken);
        }
        catch (UnauthorizedAccessException)
        {
            return OwnerLoginResult.Failed("forbidden");
        }

        var prefix = await dbContext.ApiKeys.AsNoTracking()
            .Where(x => x.Id == auth.Identity.ApiKeyId)
            .Select(x => x.Prefix)
            .SingleAsync(cancellationToken);

        var sessionToken = NewToken(48);
        var csrfToken = NewToken(32);
        var expiresAt = timeProvider.GetUtcNow().AddMinutes(options.SessionMinutes);
        dbContext.OwnerPanelSessions.Add(new OwnerPanelSession
        {
            Id = Guid.NewGuid(),
            TokenHash = ApiKeyHasher.Hash(sessionToken),
            CsrfTokenHash = ApiKeyHasher.Hash(csrfToken),
            ApiKeyId = auth.Identity.ApiKeyId,
            ExpiresAt = expiresAt
        });
        await dbContext.SaveChangesAsync(cancellationToken);
        return OwnerLoginResult.Ok(new OwnerSessionResult(sessionToken, csrfToken, expiresAt, prefix, auth.Identity.RoleCode));
    }

    public async Task<OwnerPanelSession?> ResolveAsync(string sessionToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(sessionToken) || sessionToken.Length > 256)
            return null;

        var hash = ApiKeyHasher.Hash(sessionToken);
        var now = timeProvider.GetUtcNow();
        return await dbContext.OwnerPanelSessions
            .Include(x => x.ApiKey!)
            .ThenInclude(x => x.RoleDefinition)
            .SingleOrDefaultAsync(x => x.TokenHash == hash && x.RevokedAt == null && x.ExpiresAt > now, cancellationToken);
    }

    public async Task<string?> RefreshCsrfAsync(string sessionToken, CancellationToken cancellationToken)
    {
        var session = await ResolveAsync(sessionToken, cancellationToken);
        if (session is null)
            return null;

        var csrfToken = NewToken(32);
        session.CsrfTokenHash = ApiKeyHasher.Hash(csrfToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return csrfToken;
    }

    public async Task RevokeAsync(string sessionToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(sessionToken))
            return;

        var session = await dbContext.OwnerPanelSessions
            .SingleOrDefaultAsync(x => x.TokenHash == ApiKeyHasher.Hash(sessionToken) && x.RevokedAt == null, cancellationToken);
        if (session is null)
            return;

        session.RevokedAt = timeProvider.GetUtcNow();
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static string NewToken(int byteCount) =>
        Convert.ToHexString(RandomNumberGenerator.GetBytes(byteCount)).ToLowerInvariant();
}
