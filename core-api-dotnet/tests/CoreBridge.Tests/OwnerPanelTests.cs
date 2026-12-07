using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoreBridge.Domain;
using CoreBridge.Domain.Entities;
using CoreBridge.Domain.Enums;
using CoreBridge.Infrastructure.Authentication;
using Microsoft.EntityFrameworkCore;

namespace CoreBridge.Tests;

public sealed class OwnerPanelTests(CoreBridgeFactory factory) : IClassFixture<CoreBridgeFactory>
{
    private const string OwnerKey = "panel-owner-key-0123456789abcdef0123456789abcdef";
    private const string TenantKey = "panel-tenant-key-0123456789abcdef0123456789abcde";
    private const string NoRbacKey = "panel-norbac-key-0123456789abcdef0123456789abcdef";
    private static readonly string OwnerPrefix = OwnerKey[..8];
    private static readonly string TenantPrefix = TenantKey[..8];
    private static readonly Guid TenantId = Guid.Parse("40000000-0000-0000-0000-0000000000aa");
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task LoginCreatesSessionWithHttpOnlyCookieAndReturnsCsrf()
    {
        await SeedOwnerKeyAsync();
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/owner/session", new { apiKey = OwnerKey });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var setCookie = string.Join(";", response.Headers.GetValues("Set-Cookie"));
        Assert.Contains("hermes_owner_session=", setCookie);
        Assert.Contains("httponly", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", setCookie, StringComparison.OrdinalIgnoreCase);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(JsonOptions);
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("csrfToken").GetString()));
        Assert.Equal("owner_admin", body.GetProperty("roleCode").GetString());
        Assert.Equal(OwnerKey[..8], body.GetProperty("prefix").GetString());

        await factory.UseDbAsync(async db =>
            Assert.Equal(1, await db.OwnerPanelSessions.CountAsync()));
    }

    [Fact]
    public async Task LoginRejectsInvalidTenantAndNonRbacKeys()
    {
        await SeedOwnerKeyAsync();
        await SeedPlatformKeyAsync(NoRbacKey, roleId: await CreateEmptyRoleAsync("no_rbac_read"));
        await SeedTenantKeyAsync();
        using var client = factory.CreateClient();

        using var invalid = await client.PostAsJsonAsync("/owner/session", new { apiKey = "wrong-key-000000000000000000000000000000" });
        Assert.Equal(HttpStatusCode.Unauthorized, invalid.StatusCode);

        using var tenant = await client.PostAsJsonAsync("/owner/session", new { apiKey = TenantKey });
        Assert.Equal(HttpStatusCode.Forbidden, tenant.StatusCode);

        using var noRbac = await client.PostAsJsonAsync("/owner/session", new { apiKey = NoRbacKey });
        Assert.Equal(HttpStatusCode.Forbidden, noRbac.StatusCode);
    }

    [Fact]
    public async Task OwnerApiRejectsMissingAndBogusSessions()
    {
        await SeedOwnerKeyAsync();
        using var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { HandleCookies = false });

        using var missing = await client.GetAsync("/owner/api/rbac/matrix");
        Assert.Equal(HttpStatusCode.Unauthorized, missing.StatusCode);

        using var request = new HttpRequestMessage(HttpMethod.Get, "/owner/api/rbac/matrix");
        request.Headers.Add("Cookie", "hermes_owner_session=deadbeefdeadbeef");
        using var bogus = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, bogus.StatusCode);
    }

    [Fact]
    public async Task MatrixReturnsRolesPermissionsAndKeys()
    {
        var (_, client) = await LoginOwnerAsync();

        var matrix = await client.GetFromJsonAsync<JsonElement>("/owner/api/rbac/matrix", JsonOptions);
        var roleCodes = matrix.GetProperty("roles").EnumerateArray().Select(x => x.GetProperty("code").GetString()).ToList();
        Assert.Contains("owner_admin", roleCodes);
        Assert.Contains("tenant_agent", roleCodes);
        Assert.Contains("tenant_admin", roleCodes);
        Assert.True(matrix.GetProperty("permissions").GetArrayLength() >= 20);
        var keyPrefixes = matrix.GetProperty("apiKeys").EnumerateArray().Select(x => x.GetProperty("prefix").GetString()).ToList();
        Assert.Contains(OwnerKey[..8], keyPrefixes);
    }

    [Fact]
    public async Task MutationRequiresCsrfAndTogglePersistsWithAudit()
    {
        var (login, client) = await LoginOwnerAsync();
        var csrf = login.GetProperty("csrfToken").GetString()!;

        using var noCsrf = await client.PutAsJsonAsync(
            "/owner/api/rbac/roles/tenant_agent/permissions/catalog.services.read",
            new { granted = false, reason = "probar csrf" });
        Assert.Equal(HttpStatusCode.Forbidden, noCsrf.StatusCode);
        Assert.Contains("csrf", await noCsrf.Content.ReadAsStringAsync());

        using var request = new HttpRequestMessage(HttpMethod.Put, "/owner/api/rbac/roles/tenant_agent/permissions/catalog.services.read")
        {
            Content = JsonContent.Create(new { granted = false, reason = "revocar lectura de catálogo" })
        };
        request.Headers.Add("X-CSRF-Token", csrf);
        using var revoked = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, revoked.StatusCode);

        await factory.UseDbAsync(async db =>
        {
            var grant = await db.RolePermissions
                .IgnoreQueryFilters()
                .SingleAsync(x => x.Role!.Code == "tenant_agent" && x.Permission!.Code == "catalog.services.read");
            Assert.False(grant.IsActive);
            Assert.True(await db.RbacChanges.AnyAsync(x => x.ChangeType == "permission_revoked"));
        });
    }

    [Fact]
    public async Task CreateCustomRoleAndAssignToApiKey()
    {
        var (login, client) = await LoginOwnerAsync();
        var csrf = login.GetProperty("csrfToken").GetString()!;

        using var createRequest = new HttpRequestMessage(HttpMethod.Post, "/owner/api/rbac/roles")
        {
            Content = JsonContent.Create(new { code = "support_viewer", name = "Support Viewer", description = "lectura", reason = "crear rol soporte" })
        };
        createRequest.Headers.Add("X-CSRF-Token", csrf);
        using var created = await client.SendAsync(createRequest);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);

        await SeedTenantKeyAsync();
        Guid keyId = Guid.Empty;
        Guid roleId = Guid.Empty;
        await factory.UseDbAsync(async db =>
        {
            keyId = (await db.ApiKeys.SingleAsync(x => x.Prefix == TenantPrefix)).Id;
            roleId = (await db.Roles.SingleAsync(x => x.Code == "support_viewer")).Id;
        });

        using var assignRequest = new HttpRequestMessage(HttpMethod.Put, $"/owner/api/rbac/api-keys/{keyId}/role")
        {
            Content = JsonContent.Create(new { roleCode = "support_viewer", reason = "reasignar rol de soporte" })
        };
        assignRequest.Headers.Add("X-CSRF-Token", csrf);
        using var assigned = await client.SendAsync(assignRequest);
        Assert.Equal(HttpStatusCode.OK, assigned.StatusCode);

        await factory.UseDbAsync(async db =>
        {
            var key = await db.ApiKeys.SingleAsync(x => x.Id == keyId);
            Assert.Equal(roleId, key.RoleId);
            Assert.True(await db.RbacChanges.AnyAsync(x => x.ChangeType == "api_key_role_assigned" && x.ApiKeyId == keyId));
        });
    }

    [Fact]
    public async Task AntiLockoutIsEnforcedThroughEndpoint()
    {
        var (login, client) = await LoginOwnerAsync();
        var csrf = login.GetProperty("csrfToken").GetString()!;

        using var request = new HttpRequestMessage(HttpMethod.Put, "/owner/api/rbac/roles/owner_admin/permissions/platform.rbac.manage")
        {
            Content = JsonContent.Create(new { granted = false, reason = "intentar lockout owner" })
        };
        request.Headers.Add("X-CSRF-Token", csrf);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("platform.rbac.manage", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task LogoutRevokesSessionAndBlocksFurtherRequests()
    {
        var (login, client) = await LoginOwnerAsync();
        var csrf = login.GetProperty("csrfToken").GetString()!;

        using var request = new HttpRequestMessage(HttpMethod.Delete, "/owner/api/session");
        request.Headers.Add("X-CSRF-Token", csrf);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        await factory.UseDbAsync(async db =>
            Assert.NotNull((await db.OwnerPanelSessions.SingleAsync()).RevokedAt));

        using var after = await client.GetAsync("/owner/api/rbac/matrix");
        Assert.Equal(HttpStatusCode.Unauthorized, after.StatusCode);
    }

    [Fact]
    public async Task ExpiredSessionIsRejected()
    {
        var (_, client) = await LoginOwnerAsync();
        await factory.UseDbAsync(async db =>
        {
            var session = await db.OwnerPanelSessions.SingleAsync();
            session.ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        });

        using var response = await client.GetAsync("/owner/api/rbac/matrix");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task RevokedApiKeyBreaksActiveSession()
    {
        var (_, client) = await LoginOwnerAsync();
        using var before = await client.GetAsync("/owner/api/rbac/matrix");
        Assert.Equal(HttpStatusCode.OK, before.StatusCode);

        await factory.UseDbAsync(async db =>
        {
            var key = await db.ApiKeys.SingleAsync(x => x.Prefix == OwnerPrefix);
            key.RevokedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();
        });

        using var after = await client.GetAsync("/owner/api/rbac/matrix");
        Assert.Equal(HttpStatusCode.Forbidden, after.StatusCode);
    }

    private async Task<(JsonElement login, HttpClient client)> LoginOwnerAsync()
    {
        await SeedOwnerKeyAsync();
        var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/owner/session", new { apiKey = OwnerKey });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(JsonOptions);
        return (body, client);
    }

    private async Task SeedOwnerKeyAsync()
    {
        await factory.ResetDatabaseAsync();
        await factory.UseDbAsync(async db =>
        {
            db.ApiKeys.Add(new ApiKey
            {
                Id = Guid.NewGuid(),
                KeyHash = ApiKeyHasher.Hash(OwnerKey),
                Prefix = OwnerKey[..8],
                Role = ApiKeyRole.OwnerAdmin,
                Audience = ApiKeyAudience.Platform,
                RoleId = SystemRoles.OwnerAdminId,
                TenantId = PlatformIds.PlatformTenantId,
                CreatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        });
    }

    private async Task SeedTenantKeyAsync()
    {
        await factory.UseDbAsync(async db =>
        {
            db.Tenants.Add(new Tenant { Id = TenantId, Name = "Tenant Panel", Code = "tenant-panel", Status = TenantStatus.Active, MonthlyQuotaAmount = 100m });
            db.ApiKeys.Add(new ApiKey
            {
                Id = Guid.NewGuid(),
                KeyHash = ApiKeyHasher.Hash(TenantKey),
                Prefix = TenantKey[..8],
                Role = ApiKeyRole.TenantAgent,
                Audience = ApiKeyAudience.TenantPublic,
                RoleId = SystemRoles.TenantAgentId,
                TenantId = TenantId,
                CreatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        });
    }

    private async Task SeedPlatformKeyAsync(string rawKey, Guid roleId)
    {
        await factory.UseDbAsync(async db =>
        {
            db.ApiKeys.Add(new ApiKey
            {
                Id = Guid.NewGuid(),
                KeyHash = ApiKeyHasher.Hash(rawKey),
                Prefix = rawKey[..8],
                Role = ApiKeyRole.OwnerAdmin,
                Audience = ApiKeyAudience.Platform,
                RoleId = roleId,
                TenantId = PlatformIds.PlatformTenantId,
                CreatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        });
    }

    private async Task<Guid> CreateEmptyRoleAsync(string code)
    {
        var roleId = Guid.NewGuid();
        await factory.UseDbAsync(async db =>
        {
            db.Roles.Add(new Role { Id = roleId, Code = code, Name = code, Description = "sin grants", IsSystem = false });
            await db.SaveChangesAsync();
        });
        return roleId;
    }
}
