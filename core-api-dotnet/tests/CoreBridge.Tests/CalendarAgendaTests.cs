using System.Text.Json;
using CoreBridge.Application.Calendar;
using CoreBridge.Domain;
using CoreBridge.Domain.Entities;
using CoreBridge.Domain.Enums;
using CoreBridge.Infrastructure.Authentication;
using CoreBridge.Infrastructure.Booking;
using Google.Apis.Calendar.v3.Data;
using Microsoft.EntityFrameworkCore;

namespace CoreBridge.Tests;

public sealed class CalendarAgendaTests(CoreBridgeFactory factory) : IClassFixture<CoreBridgeFactory>
{
    private const string OwnerKey = "owner-cal-key-0123456789abcdef0123456789abcdef";
    private const string AdminKey = "admin-cal-key-0123456789abcdef0123456789abcdef";
    private const string AgentKey = "agent-cal-key-0123456789abcdef0123456789abcdef";
    private static readonly Guid ClientTenantId = Guid.Parse("20000000-0000-0000-0000-000000000001");

    [Fact]
    public async Task OwnerCanCreateListUpdateAndDeleteEvents()
    {
        await factory.ResetDatabaseAsync();
        factory.CalendarWriter.Reset();
        await SeedKeysAsync();

        await using var client = await factory.CreateMcpClientAsync(OwnerKey);
        var create = await client.CallToolAsync("create_calendar_event", new Dictionary<string, object?>
        {
            ["summary"] = "Comida con familia",
            ["startAt"] = "2026-12-05T14:00:00-06:00",
            ["endAt"] = "2026-12-05T16:00:00-06:00",
            ["location"] = "CDMX"
        });
        Assert.False(create.IsError ?? false, create.Content[0].ToString());
        Assert.Equal(1, factory.CalendarWriter.CallCount);
        Assert.Equal(PlatformIds.PlatformTenantId, factory.CalendarWriter.LastInput!.TenantId);

        var eventId = factory.CalendarWriter.LastInput is null ? "" : "fake-event-1";
        var list = await client.CallToolAsync("list_calendar_events", new Dictionary<string, object?>
        {
            ["timeMin"] = "2026-12-01T00:00:00-06:00",
            ["timeMax"] = "2026-12-31T23:59:59-06:00"
        });
        Assert.False(list.IsError ?? false, list.Content[0].ToString());
        Assert.Contains("Comida con familia", list.Content[0].ToString());

        var update = await client.CallToolAsync("update_calendar_event", new Dictionary<string, object?>
        {
            ["eventId"] = eventId,
            ["summary"] = "Comida familiar corregida"
        });
        Assert.False(update.IsError ?? false, update.Content[0].ToString());
        Assert.Equal(1, factory.CalendarWriter.UpdateCount);

        var delete = await client.CallToolAsync("delete_calendar_event", new Dictionary<string, object?> { ["eventId"] = eventId });
        Assert.False(delete.IsError ?? false, delete.Content[0].ToString());
        Assert.Equal(1, factory.CalendarWriter.DeleteCount);
        Assert.Equal(eventId, factory.CalendarWriter.LastDeletedEventId);
    }

    [Fact]
    public async Task TenantAdminCanUseCalendarToolsOnOwnTenant()
    {
        await factory.ResetDatabaseAsync();
        factory.CalendarWriter.Reset();
        await SeedKeysAsync();

        await using var client = await factory.CreateMcpClientAsync(AdminKey);
        var create = await client.CallToolAsync("create_calendar_event", new Dictionary<string, object?>
        {
            ["summary"] = "Ensayo",
            ["startAt"] = "2026-12-10T18:00:00-06:00",
            ["endAt"] = "2026-12-10T20:00:00-06:00"
        });
        Assert.False(create.IsError ?? false, create.Content[0].ToString());
        Assert.Equal(ClientTenantId, factory.CalendarWriter.LastInput!.TenantId);
    }

    [Fact]
    public async Task TenantAgentIsRejectedFromAllCalendarTools()
    {
        await factory.ResetDatabaseAsync();
        factory.CalendarWriter.Reset();
        await SeedKeysAsync();

        await using var client = await factory.CreateMcpClientAsync(AgentKey);
        foreach (var (tool, args) in CalendarToolCalls())
        {
            var result = await client.CallToolAsync(tool, args);
            Assert.True(result.IsError, $"{tool} debería rechazar al agente público");
        }
        Assert.Equal(0, factory.CalendarWriter.CallCount);
        Assert.Equal(0, factory.CalendarWriter.DeleteCount);
    }

    [Theory]
    [InlineData("tenant-cal", "global-cal", false, CalendarResolution.TenantCalendar, "tenant-cal")]
    [InlineData(null, "global-cal", true, CalendarResolution.PlatformFallback, "global-cal")]
    [InlineData(null, "global-cal", false, CalendarResolution.Missing, null)]
    [InlineData(null, null, true, CalendarResolution.Missing, null)]
    public void CalendarIdResolutionFollowsFallbackRules(string? tenantCalendar, string? globalFallback, bool isPlatform, CalendarResolution expected, string? expectedCalendar)
    {
        var tenantId = isPlatform ? PlatformIds.PlatformTenantId : ClientTenantId;
        var resolution = CalendarIdResolver.Resolve(tenantId, tenantCalendar, globalFallback, out var calendarId);
        Assert.Equal(expected, resolution);
        Assert.Equal(expectedCalendar, calendarId);
    }

    [Fact]
    public async Task CalendarToolOutputSchemasDoNotUseNullableFields()
    {
        await factory.ResetDatabaseAsync();
        await SeedKeysAsync();

        await using var client = await factory.CreateMcpClientAsync(OwnerKey);
        var tools = await client.ListToolsAsync();
        var listSchema = GetOutputSchema(tools.Single(x => x.Name == "list_calendar_events"));
        var eventSchema = listSchema.GetProperty("properties").GetProperty("events").GetProperty("items");
        AssertSchemaStringProperties(eventSchema, "eventId", "summary", "location", "startAt", "endAt", "htmlLink", "status");

        foreach (var toolName in new[] { "create_calendar_event", "update_calendar_event", "delete_calendar_event" })
        {
            var schema = GetOutputSchema(tools.Single(x => x.Name == toolName));
            AssertSchemaStringProperties(schema, "eventId", "htmlLink", "message");
        }
    }

    [Fact]
    public void ResolveEventTimeUsesTenantTimeZoneForAllDayEvents()
    {
        var resolved = GoogleCalendarEventWriter.ResolveEventTime(
            new EventDateTime { Date = "2026-12-05" },
            "America/Mexico_City");

        Assert.Equal(new DateTimeOffset(2026, 12, 5, 0, 0, 0, TimeSpan.FromHours(-6)), resolved);
    }

    [Fact]
    public void ResolveEventTimePreservesTimedEventOffsets()
    {
        var expected = new DateTimeOffset(2026, 12, 5, 18, 30, 0, TimeSpan.FromHours(-6));
        var resolved = GoogleCalendarEventWriter.ResolveEventTime(
            new EventDateTime { DateTimeDateTimeOffset = expected },
            "America/Mexico_City");

        Assert.Equal(expected, resolved);
    }

    private static JsonElement GetOutputSchema(ModelContextProtocol.Client.McpClientTool tool) =>
        tool.ProtocolTool.OutputSchema!.Value;

    private static void AssertSchemaStringProperties(JsonElement schema, params string[] propertyNames)
    {
        var properties = schema.GetProperty("properties");
        var required = schema.GetProperty("required").EnumerateArray().Select(x => x.GetString()).ToArray();
        foreach (var propertyName in propertyNames)
        {
            Assert.Contains(propertyName, required);
            Assert.Equal(JsonValueKind.String, properties.GetProperty(propertyName).GetProperty("type").ValueKind);
        }
    }

    private static IEnumerable<(string, Dictionary<string, object?>)> CalendarToolCalls()
    {
        yield return ("list_calendar_events", new Dictionary<string, object?>());
        yield return ("create_calendar_event", new Dictionary<string, object?>
        {
            ["summary"] = "x",
            ["startAt"] = "2026-12-10T18:00:00-06:00",
            ["endAt"] = "2026-12-10T20:00:00-06:00"
        });
        yield return ("update_calendar_event", new Dictionary<string, object?> { ["eventId"] = "fake-event-1", ["summary"] = "y" });
        yield return ("delete_calendar_event", new Dictionary<string, object?> { ["eventId"] = "fake-event-1" });
    }

    private async Task SeedKeysAsync()
    {
        await factory.UseDbAsync(async db =>
        {
            if (!await db.Tenants.AnyAsync(x => x.Id == PlatformIds.PlatformTenantId))
                db.Tenants.Add(new Tenant { Id = PlatformIds.PlatformTenantId, Name = "Hermes Core", Status = TenantStatus.Active, MonthlyQuotaAmount = 100m });
            db.Tenants.Add(new Tenant { Id = ClientTenantId, Name = "Cliente Cal", Status = TenantStatus.Active, MonthlyQuotaAmount = 100m });
            db.ApiKeys.AddRange(
                new ApiKey
                {
                    Id = Guid.NewGuid(),
                    KeyHash = ApiKeyHasher.Hash(OwnerKey),
                    Prefix = OwnerKey[..8],
                    Role = ApiKeyRole.OwnerAdmin,
                    Audience = ApiKeyAudience.Platform,
                    RoleId = CoreBridge.Domain.SystemRoles.OwnerAdminId,
                    TenantId = PlatformIds.PlatformTenantId,
                    CreatedAt = DateTimeOffset.UtcNow
                },
                new ApiKey
                {
                    Id = Guid.NewGuid(),
                    KeyHash = ApiKeyHasher.Hash(AdminKey),
                    Prefix = AdminKey[..8],
                    Role = ApiKeyRole.TenantAdmin,
                    Audience = ApiKeyAudience.TenantInternal,
                    RoleId = CoreBridge.Domain.SystemRoles.TenantAdminId,
                    TenantId = ClientTenantId,
                    CreatedAt = DateTimeOffset.UtcNow
                },
                new ApiKey
                {
                    Id = Guid.NewGuid(),
                    KeyHash = ApiKeyHasher.Hash(AgentKey),
                    Prefix = AgentKey[..8],
                    Role = ApiKeyRole.TenantAgent,
                    Audience = ApiKeyAudience.TenantPublic,
                    RoleId = CoreBridge.Domain.SystemRoles.TenantAgentId,
                    TenantId = ClientTenantId,
                    CreatedAt = DateTimeOffset.UtcNow
                });
            await db.SaveChangesAsync();
        });
    }
}
