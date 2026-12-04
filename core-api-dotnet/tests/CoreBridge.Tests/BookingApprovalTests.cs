using System.Net;
using System.Text.Json;
using CoreBridge.Application.Booking;
using CoreBridge.Domain.Entities;
using CoreBridge.Domain.Enums;
using CoreBridge.Infrastructure.Authentication;
using Microsoft.EntityFrameworkCore;

namespace CoreBridge.Tests;

public sealed class BookingApprovalTests(CoreBridgeFactory factory) : IClassFixture<CoreBridgeFactory>
{
    private const string TenantKey = "rockers-test-key-0123456789abcdef0123456789abcdef";
    private const string AdminKey = "rockers-admin-key-0123456789abcdef0123456789abcde";
    private static readonly Guid RockersId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task SubmitCreatesInternalRequestWithoutExposingPriceOrCode()
    {
        await SeedTenantAsync();
        await using var client = await factory.CreateMcpClientAsync(TenantKey);
        var result = await SubmitAsync(client);

        Assert.False(result.IsError ?? false);
        var submitted = result.StructuredContent!.Value.Deserialize<SubmittedBookingRequest>(JsonOptions)!;
        Assert.Matches(@"^BK-\d{8}-[0-9A-F]{6}$", submitted.Folio);
        Assert.Equal("PendingOwnerReview", submitted.Status);

        var json = result.StructuredContent!.Value.GetRawText();
        Assert.DoesNotContain("confirmationCode", json);
        Assert.DoesNotContain("estimatedTotalMxn", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("35000", json);

        await factory.UseDbAsync(async db =>
        {
            var draft = await db.BookingDrafts.SingleAsync(x => x.Folio == submitted.Folio);
            Assert.Equal(BookingDraftStatus.PendingOwnerReview, draft.Status);
            Assert.NotNull(draft.EventStartAt);
            Assert.NotNull(draft.EventEndAt);
            Assert.Equal("Salón Demo", draft.VenueName);
            Assert.Equal(19.0433m, draft.Latitude);
            Assert.Equal(-98.1987m, draft.Longitude);
            Assert.Equal(150, draft.AttendanceEstimate);
        });
    }

    [Fact]
    public async Task SubmitRejectsCalendarConflictWithoutLeakingEventDetails()
    {
        await SeedTenantAsync();
        var args = SubmitArgs();
        var eventDate = DateOnly.ParseExact((string)args["eventDate"]!, "yyyy-MM-dd");
        var start = eventDate.ToDateTime(new TimeOnly(19, 0));
        factory.CalendarWriter.SeedEvent(new CalendarEventInfo("private-event", "Título privado del cliente", string.Empty, string.Empty,
            new DateTimeOffset(start, TimeSpan.Zero), new DateTimeOffset(start.AddHours(2), TimeSpan.Zero), string.Empty, "confirmed"));
        await using var client = await factory.CreateMcpClientAsync(TenantKey);

        var result = await client.CallToolAsync("submit_booking_request", args);

        Assert.True(result.IsError ?? false);
        Assert.Contains("no está disponible en Calendar", result.Content[0].ToString());
        Assert.DoesNotContain("Título privado", result.Content[0].ToString());
        await factory.UseDbAsync(async db => Assert.Empty(db.BookingDrafts));
    }

    [Fact]
    public async Task SubmitWithoutTenantCalendarReturnsExplicitConfigurationError()
    {
        await SeedTenantAsync();
        await factory.UseDbAsync(async db =>
        {
            var tenant = await db.Tenants.SingleAsync(x => x.Id == RockersId);
            tenant.CalendarId = null;
            await db.SaveChangesAsync();
        });
        await using var client = await factory.CreateMcpClientAsync(TenantKey);

        var result = await client.CallToolAsync("submit_booking_request", SubmitArgs());

        Assert.True(result.IsError ?? false);
        Assert.Contains("calendar_id configurado", result.Content[0].ToString());
    }

    [Fact]
    public async Task ApproveExposesCodeAndStartsExpiryThenAcceptCreatesPendingCalendarRequest()
    {
        await SeedTenantAsync();
        await using var publicClient = await factory.CreateMcpClientAsync(TenantKey);
        await using var adminClient = await factory.CreateMcpClientAsync(AdminKey);
        var folio = (await SubmitAsync(publicClient)).StructuredContent!.Value.Deserialize<SubmittedBookingRequest>(JsonOptions)!.Folio;

        var approve = await adminClient.CallToolAsync("approve_quote_request", new Dictionary<string, object?>
        {
            ["folio"] = folio,
            ["notes"] = "aprobado en prueba"
        });
        Assert.False(approve.IsError ?? false);
        var approved = approve.StructuredContent!.Value.Deserialize<ApprovedQuoteResult>(JsonOptions)!;
        Assert.False(approved.AlreadyReviewed);
        Assert.Equal(35000m, approved.ApprovedTotalMxn);
        Assert.False(string.IsNullOrWhiteSpace(approved.ConfirmationCode));
        Assert.Equal(30, approved.ExpiresInMinutes);

        var repeat = await adminClient.CallToolAsync("approve_quote_request", new Dictionary<string, object?> { ["folio"] = folio });
        Assert.True(repeat.StructuredContent!.Value.Deserialize<ApprovedQuoteResult>(JsonOptions)!.AlreadyReviewed);

        var accept = await publicClient.CallToolAsync("accept_approved_quote", new Dictionary<string, object?>
        {
            ["folio"] = folio,
            ["confirmationCode"] = approved.ConfirmationCode
        });
        Assert.False(accept.IsError ?? false);
        Assert.False(accept.StructuredContent!.Value.Deserialize<AcceptedQuoteResult>(JsonOptions)!.AlreadyAccepted);

        var acceptAgain = await publicClient.CallToolAsync("accept_approved_quote", new Dictionary<string, object?>
        {
            ["folio"] = folio,
            ["confirmationCode"] = approved.ConfirmationCode
        });
        Assert.True(acceptAgain.StructuredContent!.Value.Deserialize<AcceptedQuoteResult>(JsonOptions)!.AlreadyAccepted);

        await factory.UseDbAsync(async db =>
        {
            Assert.Equal(1, await db.EventRequests.CountAsync(x => x.Folio == folio));
            Assert.Equal(EventRequestStatus.PendingCalendarConfirmation, (await db.EventRequests.SingleAsync(x => x.Folio == folio)).Status);
            Assert.Equal(150, (await db.EventRequests.SingleAsync(x => x.Folio == folio)).AttendanceEstimate);
            Assert.Equal(BookingDraftStatus.ClientAccepted, (await db.BookingDrafts.SingleAsync(x => x.Folio == folio)).Status);
        });
    }

    [Fact]
    public async Task ConfirmCalendarCreatesEventOnceAndOperationOnce()
    {
        await SeedTenantAsync();
        var (folio, _) = await PrepareAcceptedAsync();
        await using var adminClient = await factory.CreateMcpClientAsync(AdminKey);

        var confirm = await adminClient.CallToolAsync("confirm_calendar_event", new Dictionary<string, object?> { ["folio"] = folio });
        Assert.False(confirm.IsError ?? false);
        var confirmed = confirm.StructuredContent!.Value.Deserialize<CalendarConfirmedResult>(JsonOptions)!;
        Assert.False(confirmed.AlreadyConfirmed);
        Assert.Equal("https://calendar.example.test/fake-event-1", confirmed.CalendarEventLink);
        Assert.Equal(19.0433m, factory.CalendarWriter.LastInput!.Latitude);
        Assert.Equal(-98.1987m, factory.CalendarWriter.LastInput!.Longitude);
        Assert.Contains("Aforo estimado: 150", factory.CalendarWriter.LastInput!.Description);
        Assert.Equal("rockers-calendar-test", factory.CalendarWriter.LastInput!.CalendarId);
        Assert.Equal("UTC", factory.CalendarWriter.LastInput!.TimeZoneId);

        var repeat = await adminClient.CallToolAsync("confirm_calendar_event", new Dictionary<string, object?> { ["folio"] = folio });
        Assert.True(repeat.StructuredContent!.Value.Deserialize<CalendarConfirmedResult>(JsonOptions)!.AlreadyConfirmed);
        Assert.Equal(1, factory.CalendarWriter.CallCount);

        await factory.UseDbAsync(async db =>
        {
            var request = await db.EventRequests.SingleAsync(x => x.Folio == folio);
            Assert.Equal(EventRequestStatus.CalendarConfirmed, request.Status);
            Assert.NotNull(request.CalendarConfirmedAt);
            Assert.Equal(1, await db.Operations.CountAsync(x => x.TenantId == RockersId));
        });
    }

    [Fact]
    public async Task ConfirmCalendarUsesTenantCalendarAndTimeZoneWhenConfigured()
    {
        await SeedTenantAsync();
        await factory.UseDbAsync(async db =>
        {
            var tenant = await db.Tenants.SingleAsync(x => x.Id == RockersId);
            tenant.CalendarId = "rockers-calendar@example.com";
            tenant.TimeZone = "America/Tijuana";
            await db.SaveChangesAsync();
        });
        var (folio, _) = await PrepareAcceptedAsync();
        await using var adminClient = await factory.CreateMcpClientAsync(AdminKey);

        var confirm = await adminClient.CallToolAsync("confirm_calendar_event", new Dictionary<string, object?> { ["folio"] = folio });
        Assert.False(confirm.IsError ?? false);
        Assert.Equal("rockers-calendar@example.com", factory.CalendarWriter.LastInput!.CalendarId);
        Assert.Equal("America/Tijuana", factory.CalendarWriter.LastInput!.TimeZoneId);

        await factory.UseDbAsync(async db =>
        {
            var request = await db.EventRequests.SingleAsync(x => x.Folio == folio);
            var tijuana = TimeZoneInfo.FindSystemTimeZoneById("America/Tijuana");
            Assert.Equal(20, TimeZoneInfo.ConvertTime(request.EventStartAt!.Value, tijuana).Hour);
            Assert.Equal(23, TimeZoneInfo.ConvertTime(request.EventEndAt!.Value, tijuana).Hour);
        });
    }

    [Fact]
    public async Task StatusHidesAmountBeforeApprovalAndShowsItAfter()
    {
        await SeedTenantAsync();
        await using var publicClient = await factory.CreateMcpClientAsync(TenantKey);
        await using var adminClient = await factory.CreateMcpClientAsync(AdminKey);
        var folio = (await SubmitAsync(publicClient)).StructuredContent!.Value.Deserialize<SubmittedBookingRequest>(JsonOptions)!.Folio;

        var before = await publicClient.CallToolAsync("get_booking_status", new Dictionary<string, object?> { ["folio"] = folio });
        var beforeResult = before.StructuredContent!.Value.Deserialize<BookingStatusResult>(JsonOptions)!;
        Assert.False(beforeResult.QuoteVisible);
        Assert.False(beforeResult.HasApprovedTotal);
        Assert.Equal(0m, beforeResult.ApprovedTotalMxn);
        Assert.Equal(string.Empty, beforeResult.CalendarEventLink);
        Assert.Equal("PendingOwnerReview", beforeResult.Status);

        await adminClient.CallToolAsync("approve_quote_request", new Dictionary<string, object?> { ["folio"] = folio });
        var after = await publicClient.CallToolAsync("get_booking_status", new Dictionary<string, object?> { ["folio"] = folio });
        var afterResult = after.StructuredContent!.Value.Deserialize<BookingStatusResult>(JsonOptions)!;
        Assert.True(afterResult.QuoteVisible);
        Assert.True(afterResult.HasApprovedTotal);
        Assert.Equal(35000m, afterResult.ApprovedTotalMxn);
    }

    [Fact]
    public async Task AdminToolsRejectTenantAgentRoleAndPublicToolsRejectTenantAdmin()
    {
        await SeedTenantAsync();
        await using var publicClient = await factory.CreateMcpClientAsync(TenantKey);
        await using var adminClient = await factory.CreateMcpClientAsync(AdminKey);

        var adminAsPublic = await adminClient.CallToolAsync("submit_booking_request", SubmitArgs());
        Assert.True(adminAsPublic.IsError ?? false);

        var publicAsAdmin = await publicClient.CallToolAsync("get_pending_quote_requests", new Dictionary<string, object?>());
        Assert.True(publicAsAdmin.IsError ?? false);
    }

    [Fact]
    public async Task RejectQuoteIsIdempotentAndBlocksAcceptance()
    {
        await SeedTenantAsync();
        await using var publicClient = await factory.CreateMcpClientAsync(TenantKey);
        await using var adminClient = await factory.CreateMcpClientAsync(AdminKey);
        var folio = (await SubmitAsync(publicClient)).StructuredContent!.Value.Deserialize<SubmittedBookingRequest>(JsonOptions)!.Folio;

        var reject = await adminClient.CallToolAsync("reject_quote_request", new Dictionary<string, object?> { ["folio"] = folio, ["notes"] = "fecha no viable" });
        Assert.False(reject.IsError ?? false);
        var repeat = await adminClient.CallToolAsync("reject_quote_request", new Dictionary<string, object?> { ["folio"] = folio });
        Assert.True(repeat.StructuredContent!.Value.Deserialize<RejectedQuoteResult>(JsonOptions)!.AlreadyReviewed);

        await factory.UseDbAsync(async db =>
        {
            var code = (await db.BookingDrafts.SingleAsync(x => x.Folio == folio)).ConfirmationCode;
            var accept = await publicClient.CallToolAsync("accept_approved_quote", new Dictionary<string, object?>
            {
                ["folio"] = folio,
                ["confirmationCode"] = code
            });
            Assert.True(accept.IsError ?? false);
        });
    }

    [Fact]
    public async Task AdjustedTotalIsUsedInEventRequest()
    {
        await SeedTenantAsync();
        await using var publicClient = await factory.CreateMcpClientAsync(TenantKey);
        await using var adminClient = await factory.CreateMcpClientAsync(AdminKey);
        var folio = (await SubmitAsync(publicClient)).StructuredContent!.Value.Deserialize<SubmittedBookingRequest>(JsonOptions)!.Folio;

        var approve = await adminClient.CallToolAsync("approve_quote_request", new Dictionary<string, object?>
        {
            ["folio"] = folio,
            ["adjustedTotalMxn"] = 30000m
        });
        var approved = approve.StructuredContent!.Value.Deserialize<ApprovedQuoteResult>(JsonOptions)!;
        Assert.Equal(30000m, approved.ApprovedTotalMxn);

        await publicClient.CallToolAsync("accept_approved_quote", new Dictionary<string, object?>
        {
            ["folio"] = folio,
            ["confirmationCode"] = approved.ConfirmationCode
        });
        await factory.UseDbAsync(async db =>
            Assert.Equal(30000m, (await db.EventRequests.SingleAsync(x => x.Folio == folio)).EstimatedTotalMxn));
    }

    [Fact]
    public async Task QuotePdfIsOnlyAvailableAfterApproval()
    {
        await SeedTenantAsync();
        await using var publicClient = await factory.CreateMcpClientAsync(TenantKey);
        await using var adminClient = await factory.CreateMcpClientAsync(AdminKey);
        var folio = (await SubmitAsync(publicClient)).StructuredContent!.Value.Deserialize<SubmittedBookingRequest>(JsonOptions)!.Folio;

        var before = await GetPdfAsync(folio, TenantKey);
        Assert.Equal(HttpStatusCode.BadRequest, before.StatusCode);

        await adminClient.CallToolAsync("approve_quote_request", new Dictionary<string, object?> { ["folio"] = folio });
        var after = await GetPdfAsync(folio, TenantKey);
        Assert.Equal(HttpStatusCode.OK, after.StatusCode);
        Assert.Equal("application/pdf", after.Content.Headers.ContentType?.MediaType);
        var bytes = await after.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Length > 2000, "el PDF debe tener contenido real");
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes[..4]));
    }

    [Fact]
    public async Task QuotePdfRequiresApiKey()
    {
        await SeedTenantAsync();
        var response = await GetPdfAsync("BK-20260101-AAAAAA", null);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<HttpResponseMessage> GetPdfAsync(string folio, string? apiKey)
    {
        var client = factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Get, $"/quotes/{folio}/pdf");
        if (apiKey is not null)
            request.Headers.Add("X-Api-Key", apiKey);
        return await client.SendAsync(request);
    }

    private async Task<(string Folio, string Code)> PrepareAcceptedAsync()
    {
        await using var publicClient = await factory.CreateMcpClientAsync(TenantKey);
        await using var adminClient = await factory.CreateMcpClientAsync(AdminKey);
        var folio = (await SubmitAsync(publicClient)).StructuredContent!.Value.Deserialize<SubmittedBookingRequest>(JsonOptions)!.Folio;
        var approve = await adminClient.CallToolAsync("approve_quote_request", new Dictionary<string, object?> { ["folio"] = folio });
        var approved = approve.StructuredContent!.Value.Deserialize<ApprovedQuoteResult>(JsonOptions)!;
        await publicClient.CallToolAsync("accept_approved_quote", new Dictionary<string, object?>
        {
            ["folio"] = folio,
            ["confirmationCode"] = approved.ConfirmationCode
        });
        return (folio, approved.ConfirmationCode);
    }

    private static ValueTask<ModelContextProtocol.Protocol.CallToolResult> SubmitAsync(ModelContextProtocol.Client.McpClient client) =>
        client.CallToolAsync("submit_booking_request", SubmitArgs());

    private static Dictionary<string, object?> SubmitArgs() => new()
    {
        ["eventType"] = "evento_privado",
        ["eventDate"] = DateTime.UtcNow.AddDays(60).ToString("yyyy-MM-dd"),
        ["startTime"] = "20:00",
        ["endTime"] = "23:00",
        ["zone"] = "puebla_local",
        ["city"] = "Puebla",
        ["venueName"] = "Salón Demo",
        ["venueAddress"] = "Av. Demo 123, Col. Centro",
        ["requesterName"] = "Promotor Prueba",
        ["requesterContact"] = "5551234567",
        ["latitude"] = 19.0433m,
        ["longitude"] = -98.1987m,
        ["attendanceEstimate"] = 150
    };

    private async Task SeedTenantAsync()
    {
        await factory.ResetDatabaseAsync();
        factory.CalendarWriter.Reset();
        await factory.UseDbAsync(async db =>
        {
            db.Tenants.Add(new Tenant { Id = RockersId, Name = "Rockers Kumbia", Status = TenantStatus.Active, MonthlyQuotaAmount = 100m, CalendarId = "rockers-calendar-test" });
            db.ApiKeys.AddRange(
                new ApiKey { Id = Guid.NewGuid(), KeyHash = ApiKeyHasher.Hash(TenantKey), Prefix = TenantKey[..8], Role = ApiKeyRole.TenantAgent, Audience = ApiKeyAudience.TenantPublic, RoleId = CoreBridge.Domain.SystemRoles.TenantAgentId, TenantId = RockersId, CreatedAt = DateTimeOffset.UtcNow },
                new ApiKey { Id = Guid.NewGuid(), KeyHash = ApiKeyHasher.Hash(AdminKey), Prefix = AdminKey[..8], Role = ApiKeyRole.TenantAdmin, Audience = ApiKeyAudience.TenantInternal, RoleId = CoreBridge.Domain.SystemRoles.TenantAdminId, TenantId = RockersId, CreatedAt = DateTimeOffset.UtcNow });
            db.EventTypes.Add(new EventType
            {
                Id = Guid.NewGuid(),
                TenantId = RockersId,
                Code = "evento_privado",
                Name = "Evento privado",
                Description = "Show privado",
                IncludesText = "Show + técnica",
                BasePriceMxn = 35000m,
                DurationMinutes = 90
            });
            db.ZoneSurcharges.Add(new ZoneSurcharge { Id = Guid.NewGuid(), TenantId = RockersId, Code = "puebla_local", Name = "Puebla capital", Percent = 0m });
            await db.SaveChangesAsync();
        });
    }
}
