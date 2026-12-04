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
    public async Task CheckAvailabilityUsesCalendarOverlapRules()
    {
        await SeedBookingTenantAsync();
        factory.CalendarWriter.SeedEvent(new CalendarEventInfo("timed", "Evento privado", string.Empty, string.Empty,
            new DateTimeOffset(2027, 3, 15, 18, 0, 0, TimeSpan.Zero), new DateTimeOffset(2027, 3, 15, 20, 0, 0, TimeSpan.Zero), string.Empty, "confirmed"));
        factory.CalendarWriter.SeedEvent(new CalendarEventInfo("all-day", "Fecha bloqueada", string.Empty, string.Empty,
            new DateTimeOffset(2027, 3, 16, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2027, 3, 17, 0, 0, 0, TimeSpan.Zero), string.Empty, "confirmed", true));
        factory.CalendarWriter.SeedEvent(new CalendarEventInfo("cancelled", "Cancelado", string.Empty, string.Empty,
            new DateTimeOffset(2027, 3, 17, 18, 0, 0, TimeSpan.Zero), new DateTimeOffset(2027, 3, 17, 23, 0, 0, TimeSpan.Zero), string.Empty, "cancelled"));
        factory.CalendarWriter.SeedEvent(new CalendarEventInfo("adjacent", "Termina justo antes", string.Empty, string.Empty,
            new DateTimeOffset(2027, 3, 18, 17, 0, 0, TimeSpan.Zero), new DateTimeOffset(2027, 3, 18, 19, 0, 0, TimeSpan.Zero), string.Empty, "confirmed"));
        await using var client = await factory.CreateMcpClientAsync(TenantKey);

        var blocked = await client.CallToolAsync("check_availability", AvailabilityArgs("2027-03-15", "19:00", "21:00"));
        var blockedResult = blocked.StructuredContent!.Value.Deserialize<AvailabilityResult>(JsonOptions)!;
        Assert.False(blockedResult.Available);
        Assert.Equal("El horario solicitado está ocupado en Calendar.", blockedResult.Reason);
        Assert.DoesNotContain("Evento privado", blockedResult.Reason);

        var allDay = await client.CallToolAsync("check_availability", AvailabilityArgs("2027-03-16", "10:00", "12:00"));
        Assert.False(allDay.StructuredContent!.Value.Deserialize<AvailabilityResult>(JsonOptions)!.Available);

        var cancelled = await client.CallToolAsync("check_availability", AvailabilityArgs("2027-03-17", "19:00", "21:00"));
        Assert.True(cancelled.StructuredContent!.Value.Deserialize<AvailabilityResult>(JsonOptions)!.Available);

        var adjacent = await client.CallToolAsync("check_availability", AvailabilityArgs("2027-03-18", "19:00", "21:00"));
        Assert.True(adjacent.StructuredContent!.Value.Deserialize<AvailabilityResult>(JsonOptions)!.Available);
    }

    private static Dictionary<string, object?> AvailabilityArgs(string date, string startTime, string endTime) => new()
    {
        ["date"] = date,
        ["startTime"] = startTime,
        ["endTime"] = endTime
    };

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
                Audience = ApiKeyAudience.TenantPublic,
                RoleId = CoreBridge.Domain.SystemRoles.TenantAgentId,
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
            db.Tenants.Add(new Tenant { Id = RockersId, Name = "Rockers Kumbia", Status = TenantStatus.Active, MonthlyQuotaAmount = 100m, CalendarId = "rockers-calendar-test" });
            db.ApiKeys.AddRange(
                new ApiKey
                {
                    Id = Guid.NewGuid(),
                    KeyHash = ApiKeyHasher.Hash(TenantKey),
                    Prefix = TenantKey[..8],
                    Role = ApiKeyRole.TenantAgent,
                    Audience = ApiKeyAudience.TenantPublic,
                    RoleId = CoreBridge.Domain.SystemRoles.TenantAgentId,
                    TenantId = RockersId,
                    CreatedAt = DateTimeOffset.UtcNow
                },
                new ApiKey
                {
                    Id = Guid.NewGuid(),
                    KeyHash = ApiKeyHasher.Hash(OwnerPilotIntegrationTests.OwnerKey),
                    Prefix = OwnerPilotIntegrationTests.OwnerKey[..8],
                    Role = ApiKeyRole.OwnerAdmin,
                    Audience = ApiKeyAudience.Platform,
                    RoleId = CoreBridge.Domain.SystemRoles.OwnerAdminId,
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
