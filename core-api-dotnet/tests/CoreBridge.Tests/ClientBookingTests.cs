using System.Text.Json;
using CoreBridge.Application.Booking;
using CoreBridge.Domain.Entities;
using CoreBridge.Domain.Enums;
using CoreBridge.Infrastructure.Authentication;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Protocol;

namespace CoreBridge.Tests;

public sealed class ClientBookingTests(CoreBridgeFactory factory) : IClassFixture<CoreBridgeFactory>
{
    private const string TenantKey = "rockers-test-key-0123456789abcdef0123456789abcdef";
    private const string OtherTenantKey = "other-test-key-0123456789abcdef0123456789abcdef";
    private static readonly Guid RockersId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private static readonly Guid OtherId = Guid.Parse("20000000-0000-0000-0000-000000000002");
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task GetServicesReturnsTenantCatalog()
    {
        await SeedBookingTenantAsync();
        await using var client = await factory.CreateMcpClientAsync(TenantKey);
        var result = await client.CallToolAsync("get_services", new Dictionary<string, object?>());
        var catalog = result.StructuredContent!.Value.Deserialize<ServiceCatalogResult>(JsonOptions)!;

        Assert.False(result.IsError ?? false);
        Assert.Equal("MXN", catalog.Currency);
        Assert.Equal(2, catalog.Services.Count);
        var privado = catalog.Services.Single(x => x.Code == "evento_privado");
        Assert.Equal(35000m, privado.BasePriceMxn);
        Assert.Equal(90, privado.DurationMinutes);
    }

    [Fact]
    public async Task GetMusiciansReturnsRosterWithAuthorizedContacts()
    {
        await SeedBookingTenantAsync();
        await factory.UseDbAsync(async db =>
        {
            db.Musicians.AddRange(
                new Musician { Id = Guid.NewGuid(), TenantId = RockersId, Name = "Vocalista Uno", Role = "Voz principal", IsAuthorizedContact = false, DisplayOrder = 2 },
                new Musician { Id = Guid.NewGuid(), TenantId = RockersId, Name = "Brenda Torres", Role = "Comitiva autorizada", Phone = "+52 2", IsAuthorizedContact = true, DisplayOrder = 1 });
            await db.SaveChangesAsync();
        });
        await using var client = await factory.CreateMcpClientAsync(TenantKey);
        var result = await client.CallToolAsync("get_musicians", new Dictionary<string, object?>());
        var roster = result.StructuredContent!.Value.Deserialize<MusicianListResult>(JsonOptions)!;

        Assert.False(result.IsError ?? false);
        Assert.Equal(2, roster.Members.Count);
        Assert.Equal("Brenda Torres", roster.Members[0].Name);
        Assert.True(roster.Members[0].IsAuthorizedContact);
        Assert.Equal("Voz principal", roster.Members[1].Role);
        Assert.Equal(string.Empty, roster.Members[1].Phone);
    }

    [Fact]
    public async Task CheckAvailabilityRespectsBlockedDates()
    {
        await SeedBookingTenantAsync();
        await factory.UseDbAsync(async db =>
        {
            db.BlockedDates.Add(new BlockedDate { Id = Guid.NewGuid(), TenantId = RockersId, Date = new DateOnly(2027, 3, 15), Reason = "Evento ya confirmado" });
            await db.SaveChangesAsync();
        });
        await using var client = await factory.CreateMcpClientAsync(TenantKey);

        var blocked = await client.CallToolAsync("check_availability", new Dictionary<string, object?> { ["date"] = "2027-03-15" });
        var blockedResult = blocked.StructuredContent!.Value.Deserialize<AvailabilityResult>(JsonOptions)!;
        Assert.False(blockedResult.Available);
        Assert.Equal("Evento ya confirmado", blockedResult.Reason);

        var free = await client.CallToolAsync("check_availability", new Dictionary<string, object?> { ["date"] = "2027-03-16" });
        Assert.True(free.StructuredContent!.Value.Deserialize<AvailabilityResult>(JsonOptions)!.Available);
    }

    [Fact]
    public async Task TenantIsolationAndRoleEnforcement()
    {
        await SeedBookingTenantAsync();
        await factory.UseDbAsync(async db =>
        {
            db.Tenants.Add(new Tenant { Id = OtherId, Name = "Otro Cliente", Status = TenantStatus.Active, MonthlyQuotaAmount = 100m });
            db.ApiKeys.Add(new ApiKey
            {
                Id = Guid.NewGuid(),
                KeyHash = ApiKeyHasher.Hash(OtherTenantKey),
                Prefix = OtherTenantKey[..8],
                Role = ApiKeyRole.TenantAgent,
                TenantId = OtherId,
                CreatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        });

        var otherClient = await factory.CreateMcpClientAsync(OtherTenantKey);
        var otherCatalog = await otherClient.CallToolAsync("get_services", new Dictionary<string, object?>());
        Assert.Empty(otherCatalog.StructuredContent!.Value.Deserialize<ServiceCatalogResult>(JsonOptions)!.Services);

        var ownerClient = await factory.CreateMcpClientAsync(OwnerPilotIntegrationTests.OwnerKey);
        var ownerCall = await ownerClient.CallToolAsync("get_services", new Dictionary<string, object?>());
        Assert.True(ownerCall.IsError ?? false);
    }

    private async Task SeedBookingTenantAsync()
    {
        await factory.ResetDatabaseAsync();
        await factory.UseDbAsync(async db =>
        {
            db.Tenants.Add(new Tenant { Id = RockersId, Name = "Rockers Kumbia", Status = TenantStatus.Active, MonthlyQuotaAmount = 100m });
            db.ApiKeys.AddRange(
                new ApiKey
                {
                    Id = Guid.NewGuid(),
                    KeyHash = ApiKeyHasher.Hash(TenantKey),
                    Prefix = TenantKey[..8],
                    Role = ApiKeyRole.TenantAgent,
                    TenantId = RockersId,
                    CreatedAt = DateTimeOffset.UtcNow
                },
                new ApiKey
                {
                    Id = Guid.NewGuid(),
                    KeyHash = ApiKeyHasher.Hash(OwnerPilotIntegrationTests.OwnerKey),
                    Prefix = OwnerPilotIntegrationTests.OwnerKey[..8],
                    Role = ApiKeyRole.OwnerAdmin,
                    CreatedAt = DateTimeOffset.UtcNow
                });
            db.EventTypes.AddRange(
                new EventType
                {
                    Id = Guid.NewGuid(),
                    TenantId = RockersId,
                    Code = "evento_privado",
                    Name = "Evento privado",
                    Description = "Show privado",
                    IncludesText = "Show + técnica",
                    BasePriceMxn = 35000m,
                    DurationMinutes = 90
                },
                new EventType
                {
                    Id = Guid.NewGuid(),
                    TenantId = RockersId,
                    Code = "baile_sonidero",
                    Name = "Baile sonidero",
                    Description = "Set sonidero",
                    IncludesText = "Set 2h",
                    BasePriceMxn = 45000m,
                    DurationMinutes = 120
                });
            db.ZoneSurcharges.AddRange(
                new ZoneSurcharge { Id = Guid.NewGuid(), TenantId = RockersId, Code = "puebla_local", Name = "Puebla capital", Percent = 0m },
                new ZoneSurcharge { Id = Guid.NewGuid(), TenantId = RockersId, Code = "puebla_estado", Name = "Estado de Puebla", Percent = 10m },
                new ZoneSurcharge { Id = Guid.NewGuid(), TenantId = RockersId, Code = "foraneo_nacional", Name = "Foráneo", Percent = 25m });
            await db.SaveChangesAsync();
        });
    }
}
