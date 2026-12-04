using System.Net;
using CoreBridge.Application.Authentication;
using CoreBridge.Application.Rbac;
using CoreBridge.Domain;
using CoreBridge.Domain.Entities;
using CoreBridge.Domain.Enums;
using CoreBridge.Infrastructure.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CoreBridge.Tests;

public sealed class RbacTests(CoreBridgeFactory factory) : IClassFixture<CoreBridgeFactory>
{
    private const string TenantKey = "rbac-tenant-key-0123456789abcdef0123456789abcdef";
    private static readonly Guid TenantId = Guid.Parse("20000000-0000-0000-0000-0000000000aa");

    [Fact]
    public async Task MigrationSeedsSystemMatrixAndPlatformTenantCode()
    {
        await factory.ResetDatabaseAsync();
        await factory.UseDbAsync(async db =>
        {
            Assert.Equal(3, await db.Roles.CountAsync(x => x.IsSystem));
            Assert.Equal(21, await db.Permissions.CountAsync(x => x.IsSystem));
            Assert.True(await db.RolePermissions.CountAsync() >= 27);
            Assert.Equal("hermes-core", (await db.Tenants.SingleAsync(x => x.Id == PlatformIds.PlatformTenantId)).Code);
            Assert.True(await db.RolePermissions.AnyAsync(x => x.RoleId == SystemRoles.TenantAgentId && x.Permission!.Code == "catalog.services.read"));
            Assert.True(await db.RolePermissions.AnyAsync(x => x.RoleId == SystemRoles.OwnerAdminId && x.Permission!.Code == "platform.rbac.manage"));
        });
    }

    [Fact]
    public async Task RevokeBlocksToolAndRegrantRestoresIt()
    {
        await SeedTenantKeyAsync(SystemRoles.TenantAgentId, ApiKeyAudience.TenantPublic);
        await using var client = await factory.CreateMcpClientAsync(TenantKey);
        var before = await client.CallToolAsync("get_services", new Dictionary<string, object?>());
        Assert.False(before.IsError ?? false);

        Guid rolePermissionId = Guid.Empty;
        await factory.UseDbAsync(async db =>
        {
            var grant = await db.RolePermissions.SingleAsync(x => x.RoleId == SystemRoles.TenantAgentId && x.Permission!.Code == "catalog.services.read");
            grant.IsActive = false;
            await db.SaveChangesAsync();
            rolePermissionId = grant.Id;
        });
        await InvalidateRoleAsync(SystemRoles.TenantAgentId);
        var revoked = await client.CallToolAsync("get_services", new Dictionary<string, object?>());
        Assert.True(revoked.IsError ?? false);

        await factory.UseDbAsync(async db =>
        {
            (await db.RolePermissions.IgnoreQueryFilters().SingleAsync(x => x.Id == rolePermissionId)).IsActive = true;
            await db.SaveChangesAsync();
        });
        await InvalidateRoleAsync(SystemRoles.TenantAgentId);
        var restored = await client.CallToolAsync("get_services", new Dictionary<string, object?>());
        Assert.False(restored.IsError ?? false);
    }

    [Fact]
    public async Task CustomRoleStartsDeniedAndGrantEnablesToolWithAudit()
    {
        await factory.ResetDatabaseAsync();
        using var scope = factory.Services.CreateScope();
        var accessor = scope.ServiceProvider.GetRequiredService<IRequestIdentityAccessor>();
        accessor.Current = new RequestIdentity(Guid.NewGuid(), SystemRoles.OwnerAdminId, SystemRoles.OwnerAdminCode, ApiKeyAudience.Platform, PlatformIds.PlatformTenantId);
        var rbac = scope.ServiceProvider.GetRequiredService<IRbacAdminService>();

        var role = await rbac.CreateCustomRoleAsync("tenant_viewer", "Tenant Viewer", "Rol de prueba", "prueba rbac custom", CancellationToken.None);
        await SeedTenantKeyAsync(role.Id, ApiKeyAudience.TenantPublic, resetDatabase: false);
        await using var client = await factory.CreateMcpClientAsync(TenantKey);
        var denied = await client.CallToolAsync("get_services", new Dictionary<string, object?>());
        Assert.True(denied.IsError ?? false);

        await rbac.SetPermissionGrantAsync("tenant_viewer", "catalog.services.read", true, "otorgar lectura de catálogo", CancellationToken.None);
        var allowed = await client.CallToolAsync("get_services", new Dictionary<string, object?>());
        Assert.False(allowed.IsError ?? false);

        await factory.UseDbAsync(async db =>
        {
            Assert.True(await db.RbacChanges.AnyAsync(x => x.ChangeType == "role_created" && x.RoleId == role.Id));
            Assert.True(await db.RbacChanges.AnyAsync(x => x.ChangeType == "permission_granted" && x.RoleId == role.Id));
        });
    }

    [Fact]
    public async Task PlatformPermissionGrantedToTenantRoleDoesNotBypassPlatformScope()
    {
        await SeedTenantKeyAsync(SystemRoles.TenantAdminId, ApiKeyAudience.TenantInternal);
        await factory.UseDbAsync(async db =>
        {
            var permission = await db.Permissions.SingleAsync(x => x.Code == "platform.reporting.orders.read");
            db.RolePermissions.Add(new RolePermission { Id = Guid.NewGuid(), RoleId = SystemRoles.TenantAdminId, PermissionId = permission.Id });
            await db.SaveChangesAsync();
        });
        await InvalidateRoleAsync(SystemRoles.TenantAdminId);

        await using var client = await factory.CreateMcpClientAsync(TenantKey);
        var result = await client.CallToolAsync("get_daily_orders", new Dictionary<string, object?>());
        Assert.True(result.IsError ?? false);
    }

    [Fact]
    public async Task PauseAndQuotaDependOnAudienceEvenWithOwnerRoleAssigned()
    {
        await factory.ResetDatabaseAsync();
        await factory.UseDbAsync(async db =>
        {
            db.Tenants.Add(new Tenant { Id = TenantId, Name = "Tenant Audiencia", Code = "tenant-audience", Status = TenantStatus.Paused, MonthlyQuotaAmount = 100m });
            db.ApiKeys.Add(new ApiKey
            {
                Id = Guid.NewGuid(),
                KeyHash = ApiKeyHasher.Hash(TenantKey),
                Prefix = TenantKey[..8],
                Role = ApiKeyRole.OwnerAdmin,
                Audience = ApiKeyAudience.TenantPublic,
                RoleId = SystemRoles.OwnerAdminId,
                TenantId = TenantId,
                CreatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        });

        using var response = await factory.PostEmptyMcpAsync(TenantKey);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("tenant_paused", await response.Content.ReadAsStringAsync());

        await factory.UseDbAsync(async db =>
        {
            var tenant = await db.Tenants.SingleAsync(x => x.Id == TenantId);
            tenant.Status = TenantStatus.Active;
            tenant.MonthlyQuotaAmount = 1m;
            db.UsageLogs.Add(new UsageLog
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                Source = "test",
                Model = "synthetic-model",
                InputTokens = 1,
                OutputTokens = 1,
                CostAmount = 1m,
                OccurredAt = DateTimeOffset.UtcNow,
                IsSynthetic = true
            });
            await db.SaveChangesAsync();
        });
        using var quotaResponse = await factory.PostEmptyMcpAsync(TenantKey);
        Assert.Equal(HttpStatusCode.Forbidden, quotaResponse.StatusCode);
        Assert.Contains("quota_exceeded", await quotaResponse.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task OwnerAdminCannotLoseLastRbacManagePath()
    {
        await factory.ResetDatabaseAsync();
        await factory.UseDbAsync(async db =>
        {
            db.ApiKeys.Add(new ApiKey
            {
                Id = Guid.NewGuid(),
                KeyHash = ApiKeyHasher.Hash("rbac-owner-key-0123456789abcdef0123456789abcdef"),
                Prefix = "rbac-own",
                Role = ApiKeyRole.OwnerAdmin,
                Audience = ApiKeyAudience.Platform,
                RoleId = SystemRoles.OwnerAdminId,
                TenantId = PlatformIds.PlatformTenantId,
                CreatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        });
        using var scope = factory.Services.CreateScope();
        var accessor = scope.ServiceProvider.GetRequiredService<IRequestIdentityAccessor>();
        accessor.Current = new RequestIdentity(Guid.NewGuid(), SystemRoles.OwnerAdminId, SystemRoles.OwnerAdminCode, ApiKeyAudience.Platform, PlatformIds.PlatformTenantId);
        var rbac = scope.ServiceProvider.GetRequiredService<IRbacAdminService>();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            rbac.SetPermissionGrantAsync(SystemRoles.OwnerAdminCode, "platform.rbac.manage", false, "intentar lockout", CancellationToken.None));
        await factory.UseDbAsync(async db =>
        {
            Assert.True(await db.RolePermissions.AnyAsync(x => x.RoleId == SystemRoles.OwnerAdminId && x.Permission!.Code == "platform.rbac.manage"));
        });
    }

    private async Task SeedTenantKeyAsync(Guid roleId, ApiKeyAudience audience, bool resetDatabase = true)
    {
        if (resetDatabase)
            await factory.ResetDatabaseAsync();
        await factory.UseDbAsync(async db =>
        {
            db.Tenants.Add(new Tenant { Id = TenantId, Name = "Tenant RBAC", Code = "tenant-rbac", Status = TenantStatus.Active, MonthlyQuotaAmount = 100m });
            db.ApiKeys.Add(new ApiKey
            {
                Id = Guid.NewGuid(),
                KeyHash = ApiKeyHasher.Hash(TenantKey),
                Prefix = TenantKey[..8],
                Role = ApiKeyRole.TenantAgent,
                Audience = audience,
                RoleId = roleId,
                TenantId = TenantId,
                CreatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        });
    }

    private async Task InvalidateRoleAsync(Guid roleId)
    {
        using var scope = factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<IPermissionAuthorizer>().InvalidateRole(roleId);
        await Task.CompletedTask;
    }
}
