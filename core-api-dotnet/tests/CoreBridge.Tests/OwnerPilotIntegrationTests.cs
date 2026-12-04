using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using CoreBridge.Application.Reporting;
using CoreBridge.Domain.Entities;
using CoreBridge.Domain.Enums;
using CoreBridge.Infrastructure.Authentication;
using CoreBridge.Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Protocol;

namespace CoreBridge.Tests;

public sealed class OwnerPilotIntegrationTests(CoreBridgeFactory factory) : IClassFixture<CoreBridgeFactory>
{
    public const string OwnerKey = "owner-test-key-0123456789abcdef0123456789abcdef";
    private const string TenantKey = "tenant-test-key-0123456789abcdef0123456789abcdef";
    private static readonly Guid TenantZeroId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid TenantOneId = Guid.Parse("10000000-0000-0000-0000-000000000002");
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-valid-key")]
    public async Task MissingOrInvalidApiKeyReturns401(string? apiKey)
    {
        await factory.ResetDatabaseAsync();
        using var response = await factory.PostEmptyMcpAsync(apiKey);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task RevokedAndExpiredApiKeysReturn401()
    {
        await factory.ResetDatabaseAsync();
        const string revokedKey = "revoked-test-key-0123456789abcdef0123456789abcdef";
        const string expiredKey = "expired-test-key-0123456789abcdef0123456789abcdef";
        await factory.UseDbAsync(async db =>
        {
            db.ApiKeys.AddRange(NewOwnerKey(revokedKey, revokedAt: DateTimeOffset.UtcNow), NewOwnerKey(expiredKey, expiresAt: DateTimeOffset.UtcNow.AddMinutes(-1)));
            await db.SaveChangesAsync();
        });

        using var revokedResponse = await factory.PostEmptyMcpAsync(revokedKey);
        using var expiredResponse = await factory.PostEmptyMcpAsync(expiredKey);
        Assert.Equal(HttpStatusCode.Unauthorized, revokedResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, expiredResponse.StatusCode);
    }

    [Fact]
    public async Task TenantAgentCannotCallOwnerReports()
    {
        await factory.ResetDatabaseAsync();
        await SeedTenantAgentAsync(TenantStatus.Active, 100m, 0m);
        await using var client = await factory.CreateMcpClientAsync(TenantKey);
        var result = await client.CallToolAsync("get_daily_orders", new Dictionary<string, object?> { ["date"] = "2026-01-15" });
        Assert.True(result.IsError);
        Assert.Contains("get_daily_orders", result.Content[0].ToString());
    }

    [Theory]
    [InlineData(TenantStatus.Paused, 100, 0, "tenant_paused")]
    [InlineData(TenantStatus.Active, 10, 10, "quota_exceeded")]
    public async Task PausedTenantOrExhaustedQuotaReturns403(TenantStatus status, int quota, int used, string error)
    {
        await factory.ResetDatabaseAsync();
        await SeedTenantAgentAsync(status, quota, used);
        using var response = await factory.PostEmptyMcpAsync(TenantKey);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains(error, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task AllToolsExposeCorrectAnnotationsAndNoTenantArgument()
    {
        await factory.ResetDatabaseAsync();
        await SeedOwnerAsync();
        await using var client = await factory.CreateMcpClientAsync(OwnerKey);
        var tools = await client.ListToolsAsync();

        Assert.Equal(
            ["accept_approved_quote", "approve_quote_request", "check_availability", "confirm_calendar_event", "create_calendar_event", "delete_calendar_event", "find_booking", "get_booking_funnel", "get_booking_status", "get_daily_orders", "get_musicians", "get_pending_calendar_confirmations", "get_pending_quote_requests", "get_services", "get_tenant_inventory", "get_usage", "list_calendar_events", "reject_calendar_event", "reject_quote_request", "submit_booking_request", "update_calendar_event"],
            tools.Select(x => x.Name).Order().ToArray());
        foreach (var tool in tools)
        {
            Assert.Equal(
                tool.Name is "delete_calendar_event",
                tool.ProtocolTool.Annotations?.DestructiveHint ?? false);
            Assert.Equal(
                tool.Name is "get_daily_orders" or "get_usage" or "get_services" or "get_musicians" or "check_availability" or "get_booking_status" or "get_pending_calendar_confirmations" or "get_pending_quote_requests" or "list_calendar_events" or "find_booking" or "get_booking_funnel" or "get_tenant_inventory",
                tool.ProtocolTool.Annotations?.ReadOnlyHint ?? false);
            Assert.Equal(
                tool.Name is not ("submit_booking_request" or "create_calendar_event"),
                tool.ProtocolTool.Annotations?.IdempotentHint ?? false);
            var properties = tool.ProtocolTool.InputSchema.GetProperty("properties").EnumerateObject().Select(x => x.Name).ToArray();
            Assert.DoesNotContain("TenantId", properties, StringComparer.OrdinalIgnoreCase);
            Assert.DoesNotContain("tenant_id", properties, StringComparer.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task DailyOrdersReturnsCorrectAggregatesAndSyntheticMarker()
    {
        await factory.ResetDatabaseAsync();
        await SeedOwnerWithTenantsAsync();
        await factory.UseDbAsync(async db =>
        {
            db.Operations.AddRange(
                NewOperation(TenantZeroId, 125.50m, new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.Zero)),
                NewOperation(TenantZeroId, 74.50m, new DateTimeOffset(2026, 1, 15, 11, 0, 0, TimeSpan.Zero)),
                NewOperation(TenantZeroId, 999m, new DateTimeOffset(2026, 1, 16, 10, 0, 0, TimeSpan.Zero)),
                NewOperation(TenantOneId, 50m, new DateTimeOffset(2026, 1, 15, 12, 0, 0, TimeSpan.Zero)));
            await db.SaveChangesAsync();
        });
        await using var client = await factory.CreateMcpClientAsync(OwnerKey);
        var result = await client.CallToolAsync("get_daily_orders", new Dictionary<string, object?> { ["date"] = "2026-01-15" });
        var report = result.StructuredContent!.Value.Deserialize<DailyOrdersReport>(JsonOptions)!;

        Assert.False(result.IsError ?? false);
        Assert.Equal(new DateOnly(2026, 1, 15), report.Date);
        Assert.True(report.IsSynthetic);
        var zero = report.Tenants.Single(x => x.TenantId == TenantZeroId);
        var one = report.Tenants.Single(x => x.TenantId == TenantOneId);
        Assert.Equal(2, zero.OperationCount);
        Assert.Equal(200m, zero.Totals.Single(x => x.Currency == "USD").Amount);
        Assert.Equal(50m, one.Totals.Single(x => x.Currency == "USD").Amount);
    }

    [Fact]
    public async Task UsageReturnsCorrectTokensCostQuotaAndRounding()
    {
        await factory.ResetDatabaseAsync();
        await SeedOwnerWithTenantsAsync();
        await factory.UseDbAsync(async db =>
        {
            db.UsageLogs.AddRange(
                NewUsage(TenantZeroId, 1200, 300, 0.012500m, new DateTimeOffset(2026, 1, 10, 10, 0, 0, TimeSpan.Zero)),
                NewUsage(TenantZeroId, 100, 50, 0.007500m, new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.Zero)),
                NewUsage(TenantZeroId, 9999, 9999, 99m, new DateTimeOffset(2026, 2, 1, 10, 0, 0, TimeSpan.Zero)),
                NewUsage(TenantOneId, 500, 100, 0.005000m, new DateTimeOffset(2026, 1, 20, 10, 0, 0, TimeSpan.Zero)));
            await db.SaveChangesAsync();
        });
        await using var client = await factory.CreateMcpClientAsync(OwnerKey);
        var result = await client.CallToolAsync("get_usage", new Dictionary<string, object?> { ["month"] = "2026-01" });
        var report = result.StructuredContent!.Value.Deserialize<UsageReport>(JsonOptions)!;
        var zero = report.Tenants.Single(x => x.TenantId == TenantZeroId);
        var one = report.Tenants.Single(x => x.TenantId == TenantOneId);

        Assert.False(result.IsError ?? false);
        Assert.Equal("2026-01", report.Month);
        Assert.True(report.IsSynthetic);
        Assert.Equal(1300, zero.InputTokens);
        Assert.Equal(350, zero.OutputTokens);
        Assert.Equal(0.020000m, zero.CostAmount);
        Assert.Equal(0.02m, zero.UsagePercent);
        Assert.Equal(0.01m, one.UsagePercent);
    }

    [Fact]
    public async Task StatelessInitializeDoesNotReturnSessionId()
    {
        await factory.ResetDatabaseAsync();
        await SeedOwnerAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/mcp")
        {
            Content = new StringContent(
                "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{\"protocolVersion\":\"2025-11-25\",\"capabilities\":{},\"clientInfo\":{\"name\":\"tests\",\"version\":\"1.0\"}}}",
                Encoding.UTF8,
                "application/json")
        };
        request.Headers.Add("X-Api-Key", OwnerKey);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        using var response = await factory.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(response.Headers.Contains("Mcp-Session-Id"));
    }

    [Fact]
    public async Task DevelopmentSeedIsIdempotent()
    {
        await factory.ResetDatabaseAsync();
        await factory.UseDbAsync(async db =>
        {
            var seeder = new DevelopmentDataSeeder(db, new DevelopmentSeedOptions { ApiKey = OwnerKey }, TimeProvider.System);
            await seeder.SeedAsync();
            await seeder.SeedAsync();
        });
        await factory.UseDbAsync(async db =>
        {
            Assert.Equal(5, await db.Tenants.CountAsync());
            Assert.Equal(1, await db.ApiKeys.CountAsync());
            Assert.Equal(5, await db.Operations.CountAsync());
            Assert.Equal(4, await db.UsageLogs.CountAsync());
            Assert.Equal(7, await db.EventTypes.CountAsync());
            Assert.Equal(6, await db.ZoneSurcharges.CountAsync());
            Assert.Equal(0, await db.BlockedDates.CountAsync());
        });
    }

    [Fact]
    public async Task HealthAndReadinessEndpointsRespondSuccessfully()
    {
        using var health = await factory.CreateClient().GetAsync("/health");
        using var ready = await factory.CreateClient().GetAsync("/ready");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
    }

    private async Task SeedOwnerAsync()
    {
        await factory.UseDbAsync(async db =>
        {
            db.ApiKeys.Add(NewOwnerKey(OwnerKey));
            await db.SaveChangesAsync();
        });
    }

    private async Task SeedOwnerWithTenantsAsync()
    {
        await factory.UseDbAsync(async db =>
        {
            db.Tenants.AddRange(
                new Tenant { Id = TenantZeroId, Name = "Cliente 0", Status = TenantStatus.Active, MonthlyQuotaAmount = 100m },
                new Tenant { Id = TenantOneId, Name = "Cliente 1", Status = TenantStatus.Active, MonthlyQuotaAmount = 100m });
            db.ApiKeys.Add(NewOwnerKey(OwnerKey));
            await db.SaveChangesAsync();
        });
    }

    private async Task SeedTenantAgentAsync(TenantStatus status, decimal quota, decimal used)
    {
        await factory.UseDbAsync(async db =>
        {
            db.Tenants.Add(new Tenant { Id = TenantZeroId, Name = "Cliente 0", Status = status, MonthlyQuotaAmount = quota });
            db.ApiKeys.Add(new ApiKey
            {
                Id = Guid.NewGuid(),
                KeyHash = ApiKeyHasher.Hash(TenantKey),
                Prefix = TenantKey[..8],
                Role = ApiKeyRole.TenantAgent,
                Audience = ApiKeyAudience.TenantPublic,
                RoleId = CoreBridge.Domain.SystemRoles.TenantAgentId,
                TenantId = TenantZeroId,
                CreatedAt = DateTimeOffset.UtcNow
            });
            if (used > 0m)
                db.UsageLogs.Add(NewUsage(TenantZeroId, 1, 1, used, DateTimeOffset.UtcNow));
            await db.SaveChangesAsync();
        });
    }

    private static ApiKey NewOwnerKey(string rawKey, DateTimeOffset? revokedAt = null, DateTimeOffset? expiresAt = null) => new()
    {
        Id = Guid.NewGuid(),
        KeyHash = ApiKeyHasher.Hash(rawKey),
        Prefix = rawKey[..8],
        Role = ApiKeyRole.OwnerAdmin,
        Audience = ApiKeyAudience.Platform,
        RoleId = CoreBridge.Domain.SystemRoles.OwnerAdminId,
        TenantId = CoreBridge.Domain.PlatformIds.PlatformTenantId,
        CreatedAt = DateTimeOffset.UtcNow,
        RevokedAt = revokedAt,
        ExpiresAt = expiresAt
    };

    private static Operation NewOperation(Guid tenantId, decimal total, DateTimeOffset occurredAt) => new()
    {
        Id = Guid.NewGuid(),
        TenantId = tenantId,
        Type = OperationType.Order,
        Status = OperationStatus.Completed,
        Total = total,
        Currency = "USD",
        OccurredAt = occurredAt,
        IsSynthetic = true
    };

    private static UsageLog NewUsage(Guid tenantId, long input, long output, decimal cost, DateTimeOffset occurredAt) => new()
    {
        Id = Guid.NewGuid(),
        TenantId = tenantId,
        Source = "test",
        Model = "synthetic-model",
        InputTokens = input,
        OutputTokens = output,
        CostAmount = cost,
        OccurredAt = occurredAt,
        IsSynthetic = true
    };
}
