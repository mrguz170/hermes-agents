using System.Text.Json;
using CoreBridge.Application.Operations;
using CoreBridge.Domain;
using CoreBridge.Domain.Entities;
using CoreBridge.Domain.Enums;
using CoreBridge.Infrastructure.Authentication;
using Microsoft.EntityFrameworkCore;

namespace CoreBridge.Tests;

public sealed class OwnerOperationsTests(CoreBridgeFactory factory) : IClassFixture<CoreBridgeFactory>
{
    private static readonly Guid TenantId = Guid.Parse("30000000-0000-0000-0000-0000000000aa");
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task FunnelTraceAndInventoryAreOwnerOnlyAndDoNotExposeTenantIdsOrContacts()
    {
        await SeedAsync();
        await using var owner = await factory.CreateMcpClientAsync(OwnerPilotIntegrationTests.OwnerKey);

        var funnelCall = await owner.CallToolAsync("get_booking_funnel", new Dictionary<string, object?> { ["tenantCode"] = "rockers", ["includePendingItems"] = true });
        Assert.False(funnelCall.IsError ?? false);
        var funnel = funnelCall.StructuredContent!.Value.Deserialize<BookingFunnelResult>(JsonOptions)!;
        var tenant = funnel.Tenants.Single();
        Assert.Equal("rockers", tenant.TenantCode);
        Assert.Equal(1, tenant.QuotePendingReview);
        Assert.Single(tenant.PendingItems);
        Assert.Equal("RK-TEST-0001", tenant.PendingItems[0].Folio);
        var raw = funnelCall.StructuredContent!.Value.GetRawText();
        Assert.DoesNotContain("tenantId", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("555-secret", raw, StringComparison.OrdinalIgnoreCase);

        var traceCall = await owner.CallToolAsync("find_booking", new Dictionary<string, object?> { ["folio"] = "RK-TEST-0001" });
        var trace = traceCall.StructuredContent!.Value.Deserialize<BookingTraceResult>(JsonOptions)!;
        Assert.True(trace.Found);
        Assert.Equal("quote_pending_review", trace.Stage);
        Assert.Equal("RK-TEST-0001", trace.Folio);
        Assert.DoesNotContain("555-secret", traceCall.StructuredContent!.Value.GetRawText());

        var inventoryCall = await owner.CallToolAsync("get_tenant_inventory", new Dictionary<string, object?> { ["tenantCode"] = "rockers" });
        var inventory = inventoryCall.StructuredContent!.Value.Deserialize<TenantInventoryResult>(JsonOptions)!;
        var inventoryTenant = inventory.Tenants.Single();
        Assert.Equal("rockers", inventoryTenant.TenantCode);
        Assert.True(inventoryTenant.HasCalendarConfigured);
        Assert.DoesNotContain("calendar-id-secret", inventoryCall.StructuredContent!.Value.GetRawText());
        Assert.DoesNotContain("tenantId", inventoryCall.StructuredContent!.Value.GetRawText(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task TenantKeyCannotUseOwnerOperationsTools()
    {
        await SeedAsync();
        const string tenantKey = "tenant-ops-key-0123456789abcdef0123456789abcdef";
        await factory.UseDbAsync(async db =>
        {
            db.ApiKeys.Add(new ApiKey
            {
                Id = Guid.NewGuid(),
                KeyHash = ApiKeyHasher.Hash(tenantKey),
                Prefix = tenantKey[..8],
                Role = ApiKeyRole.TenantAgent,
                Audience = ApiKeyAudience.TenantPublic,
                RoleId = SystemRoles.TenantAgentId,
                TenantId = TenantId,
                CreatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        });
        await using var tenantClient = await factory.CreateMcpClientAsync(tenantKey);
        var denied = await tenantClient.CallToolAsync("get_tenant_inventory", new Dictionary<string, object?>());
        Assert.True(denied.IsError ?? false);
    }

    private async Task SeedAsync()
    {
        await factory.ResetDatabaseAsync();
        await factory.UseDbAsync(async db =>
        {
            db.Tenants.Add(new Tenant
            {
                Id = TenantId,
                Name = "Rockers",
                Code = "rockers",
                Status = TenantStatus.Active,
                MonthlyQuotaAmount = 100m,
                CalendarId = "calendar-id-secret",
                TimeZone = "America/Mexico_City"
            });
            db.ApiKeys.Add(new ApiKey
            {
                Id = Guid.NewGuid(),
                KeyHash = ApiKeyHasher.Hash(OwnerPilotIntegrationTests.OwnerKey),
                Prefix = OwnerPilotIntegrationTests.OwnerKey[..8],
                Role = ApiKeyRole.OwnerAdmin,
                Audience = ApiKeyAudience.Platform,
                RoleId = SystemRoles.OwnerAdminId,
                TenantId = PlatformIds.PlatformTenantId,
                CreatedAt = DateTimeOffset.UtcNow
            });
            db.BookingDrafts.Add(new BookingDraft
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                Folio = "RK-TEST-0001",
                ConfirmationCode = "123456",
                EventTypeCode = "xv",
                EventTypeName = "XV años",
                EventDate = new DateOnly(2026, 6, 20),
                EventStartAt = new DateTimeOffset(2026, 6, 20, 20, 0, 0, TimeSpan.Zero),
                EventEndAt = new DateTimeOffset(2026, 6, 21, 1, 0, 0, TimeSpan.Zero),
                ZoneCode = "centro",
                ZoneName = "Centro",
                City = "Chilpancingo",
                RequesterName = "Cliente Privado",
                RequesterContact = "555-secret",
                BasePriceMxn = 1000m,
                SurchargePercent = 0m,
                SurchargeAmountMxn = 0m,
                EstimatedTotalMxn = 1000m,
                Status = BookingDraftStatus.PendingOwnerReview,
                ExpiresAt = DateTimeOffset.UtcNow.AddDays(1)
            });
            await db.SaveChangesAsync();
        });
    }
}
