using CoreBridge.Application.Authentication;
using CoreBridge.Domain.Enums;
using CoreBridge.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CoreBridge.Infrastructure.Authentication;

public sealed class ApiKeyAuthenticator(CoreBridgeDbContext dbContext, TimeProvider timeProvider) : IApiKeyAuthenticator
{
    public async Task<AuthenticationResult> AuthenticateAsync(string apiKey, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(apiKey) || apiKey.Length > 256)
            return AuthenticationResult.Failed("invalid_api_key");

        var hash = ApiKeyHasher.Hash(apiKey);
        var now = timeProvider.GetUtcNow();
        var key = await dbContext.ApiKeys.AsNoTracking()
            .Include(x => x.Tenant)
            .Include(x => x.RoleDefinition)
            .SingleOrDefaultAsync(x => x.KeyHash == hash, cancellationToken);

        if (key is null || key.RevokedAt is not null || key.ExpiresAt <= now || key.RoleDefinition is null)
            return AuthenticationResult.Failed("invalid_api_key");

        if (key.Audience == ApiKeyAudience.TenantPublic)
        {
            if (key.TenantId is null || key.Tenant is null)
                return AuthenticationResult.Failed("invalid_api_key");
            if (key.Tenant.Status != TenantStatus.Active)
                return AuthenticationResult.Failed("tenant_paused");

            var monthStart = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
            var used = await dbContext.UsageLogs.AsNoTracking()
                .Where(x => x.TenantId == key.TenantId && x.CostCurrency == key.Tenant.MonthlyQuotaCurrency && x.OccurredAt >= monthStart && x.OccurredAt < monthStart.AddMonths(1))
                .SumAsync(x => (decimal?)x.CostAmount, cancellationToken) ?? 0m;
            if (used >= key.Tenant.MonthlyQuotaAmount)
                return AuthenticationResult.Failed("quota_exceeded");
        }

        return AuthenticationResult.Success(new RequestIdentity(key.Id, key.RoleId, key.RoleDefinition.Code, key.Audience, key.TenantId));
    }
}
