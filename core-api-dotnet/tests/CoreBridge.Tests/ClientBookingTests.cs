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
                new Musician { Id = Guid.NewGuid(), TenantId = RockersId, Name = "Vocalista Uno", Role = "Voz principal", Phone = "+52 1", IsAuthorizedContact = false, DisplayOrder = 2 },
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
    public async Task PrepareBookingCalculatesBasePlusZoneAndExpires()
    {
        await SeedBookingTenantAsync();
        await using var client = await factory.CreateMcpClientAsync(TenantKey);
        var result = await client.CallToolAsync("prepare_booking", new Dictionary<string, object?>
        {
            ["eventType"] = "evento_privado",
            ["eventDate"] = FutureDate(60),
            ["zone"] = "foraneo_nacional",
            ["city"] = "CDMX",
            ["requesterName"] = "Promotor Prueba",
            ["requesterContact"] = "5551234567"
        });
        var prepared = result.StructuredContent!.Value.Deserialize<PreparedBooking>(JsonOptions)!;

        Assert.False(result.IsError ?? false);
        Assert.Equal(35000m, prepared.BasePriceMxn);
        Assert.Equal(25m, prepared.SurchargePercent);
        Assert.Equal(8750m, prepared.SurchargeAmountMxn);
        Assert.Equal(43750m, prepared.EstimatedTotalMxn);
        Assert.Equal("MXN", prepared.Currency);
        Assert.Matches(@"^BK-\d{8}-[0-9A-F]{6}$", prepared.Folio);
        Assert.Equal(30, prepared.ExpiresInMinutes);

        await factory.UseDbAsync(async db =>
        {
            var draft = await db.BookingDrafts.SingleAsync(x => x.Folio == prepared.Folio);
            Assert.Equal(BookingDraftStatus.Pending, draft.Status);
            Assert.True(draft.ExpiresAt > DateTimeOffset.UtcNow);
        });
    }

    [Fact]
    public async Task ConfirmBookingCreatesSingleRequestAndOperation()
    {
        await SeedBookingTenantAsync();
        var prepared = await PrepareAsync("baile_sonidero", "puebla_local");
        var client = await factory.CreateMcpClientAsync(TenantKey);
        var result = await client.CallToolAsync("confirm_booking", new Dictionary<string, object?>
        {
            ["folio"] = prepared.Folio,
            ["confirmationCode"] = prepared.ConfirmationCode
        });
        var confirmed = result.StructuredContent!.Value.Deserialize<ConfirmedBooking>(JsonOptions)!;

        Assert.False(result.IsError ?? false);
        Assert.False(confirmed.AlreadyConfirmed);
        Assert.Equal(45000m, confirmed.EstimatedTotalMxn);
        Assert.Equal("PendingGestion", confirmed.Status);

        await factory.UseDbAsync(async db =>
        {
            Assert.Equal(1, await db.EventRequests.CountAsync(x => x.Folio == prepared.Folio));
            var op = await db.Operations.SingleAsync(x => x.TenantId == RockersId);
            Assert.Equal(OperationType.Booking, op.Type);
            Assert.Equal("MXN", op.Currency);
            Assert.Equal(45000m, op.Total);
            Assert.False(op.IsSynthetic);
            Assert.Equal(BookingDraftStatus.Confirmed, (await db.BookingDrafts.SingleAsync(x => x.Folio == prepared.Folio)).Status);
        });
    }

    [Fact]
    public async Task DuplicateConfirmReturnsSameFolioWithoutDuplicates()
    {
        await SeedBookingTenantAsync();
        var prepared = await PrepareAsync("evento_privado", "puebla_estado");
        var client = await factory.CreateMcpClientAsync(TenantKey);
        var args = new Dictionary<string, object?> { ["folio"] = prepared.Folio, ["confirmationCode"] = prepared.ConfirmationCode };

        var first = await client.CallToolAsync("confirm_booking", args);
        var second = await client.CallToolAsync("confirm_booking", args);
        var firstResult = first.StructuredContent!.Value.Deserialize<ConfirmedBooking>(JsonOptions)!;
        var secondResult = second.StructuredContent!.Value.Deserialize<ConfirmedBooking>(JsonOptions)!;

        Assert.False(firstResult.AlreadyConfirmed);
        Assert.True(secondResult.AlreadyConfirmed);
        Assert.Equal(firstResult.Folio, secondResult.Folio);

        await factory.UseDbAsync(async db =>
        {
            Assert.Equal(1, await db.EventRequests.CountAsync(x => x.Folio == prepared.Folio));
            Assert.Equal(1, await db.Operations.CountAsync(x => x.TenantId == RockersId));
        });
    }

    [Theory]
    [InlineData("wrong-code")]
    [InlineData("0000")]
    public async Task ConfirmWithWrongCodeIsRejected(string code)
    {
        await SeedBookingTenantAsync();
        var prepared = await PrepareAsync("evento_privado", "puebla_local");
        var client = await factory.CreateMcpClientAsync(TenantKey);
        var result = await client.CallToolAsync("confirm_booking", new Dictionary<string, object?>
        {
            ["folio"] = prepared.Folio,
            ["confirmationCode"] = code
        });

        Assert.True(result.IsError ?? false);
        await factory.UseDbAsync(async db => Assert.Equal(0, await db.EventRequests.CountAsync()));
    }

    [Fact]
    public async Task ConfirmExpiredDraftIsRejected()
    {
        await SeedBookingTenantAsync();
        var prepared = await PrepareAsync("evento_privado", "puebla_local");
        await factory.UseDbAsync(async db =>
        {
            var draft = await db.BookingDrafts.SingleAsync(x => x.Folio == prepared.Folio);
            draft.ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        });
        var client = await factory.CreateMcpClientAsync(TenantKey);
        var result = await client.CallToolAsync("confirm_booking", new Dictionary<string, object?>
        {
            ["folio"] = prepared.Folio,
            ["confirmationCode"] = prepared.ConfirmationCode
        });

        Assert.True(result.IsError ?? false);
        await factory.UseDbAsync(async db =>
        {
            Assert.Equal(0, await db.EventRequests.CountAsync());
            Assert.Equal(BookingDraftStatus.Expired, (await db.BookingDrafts.SingleAsync()).Status);
        });
    }

    [Fact]
    public async Task PrepareOnBlockedDateAndPastDateAreRejected()
    {
        await SeedBookingTenantAsync();
        await factory.UseDbAsync(async db =>
        {
            db.BlockedDates.Add(new BlockedDate { Id = Guid.NewGuid(), TenantId = RockersId, Date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(45)), Reason = "Fecha apartada" });
            await db.SaveChangesAsync();
        });
        var client = await factory.CreateMcpClientAsync(TenantKey);

        var blockedResult = await client.CallToolAsync("prepare_booking", new Dictionary<string, object?>
        {
            ["eventType"] = "evento_privado",
            ["eventDate"] = FutureDate(45),
            ["zone"] = "puebla_local",
            ["city"] = "Puebla",
            ["requesterName"] = "A",
            ["requesterContact"] = "1"
        });
        Assert.True(blockedResult.IsError ?? false);

        var pastResult = await client.CallToolAsync("prepare_booking", new Dictionary<string, object?>
        {
            ["eventType"] = "evento_privado",
            ["eventDate"] = "2020-01-01",
            ["zone"] = "puebla_local",
            ["city"] = "Puebla",
            ["requesterName"] = "A",
            ["requesterContact"] = "1"
        });
        Assert.True(pastResult.IsError ?? false);
        await factory.UseDbAsync(async db => Assert.Equal(0, await db.BookingDrafts.CountAsync()));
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

        var rockersPrepared = await PrepareAsync("evento_privado", "puebla_local");
        var otherConfirm = await otherClient.CallToolAsync("confirm_booking", new Dictionary<string, object?>
        {
            ["folio"] = rockersPrepared.Folio,
            ["confirmationCode"] = rockersPrepared.ConfirmationCode
        });
        Assert.True(otherConfirm.IsError ?? false);

        var ownerClient = await factory.CreateMcpClientAsync(OwnerPilotIntegrationTests.OwnerKey);
        var ownerCall = await ownerClient.CallToolAsync("get_services", new Dictionary<string, object?>());
        Assert.True(ownerCall.IsError ?? false);
    }

    private static string FutureDate(int days) => DateTime.UtcNow.AddDays(days).ToString("yyyy-MM-dd");

    private async Task<PreparedBooking> PrepareAsync(string eventType, string zone)
    {
        var client = await factory.CreateMcpClientAsync(TenantKey);
        var result = await client.CallToolAsync("prepare_booking", new Dictionary<string, object?>
        {
            ["eventType"] = eventType,
            ["eventDate"] = FutureDate(60),
            ["zone"] = zone,
            ["city"] = "Puebla",
            ["requesterName"] = "Promotor Prueba",
            ["requesterContact"] = "5551234567"
        });
        Assert.False(result.IsError ?? false);
        return result.StructuredContent!.Value.Deserialize<PreparedBooking>(JsonOptions)!;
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
