using System.Globalization;
using CoreBridge.Application.Authentication;
using CoreBridge.Application.Booking;
using CoreBridge.Application.Reporting;
using CoreBridge.Domain.Enums;

namespace CoreBridge.Application.Calendar;

public sealed record AgendaEventItem(
    string EventId,
    string Summary,
    string Location,
    DateTimeOffset StartAt,
    DateTimeOffset EndAt,
    string HtmlLink,
    string Status);

public sealed record AgendaEventListResult(IReadOnlyList<AgendaEventItem> Events, int Count, string TimeZone);

public sealed record AgendaEventResult(string EventId, string HtmlLink, string Message);

public interface ICalendarAgendaService
{
    Task<AgendaEventListResult> ListEventsAsync(string? timeMin, string? timeMax, int? maxResults, CancellationToken cancellationToken);
    Task<AgendaEventResult> CreateEventAsync(string summary, string startAt, string endAt, string? location, string? description, CancellationToken cancellationToken);
    Task<AgendaEventResult> UpdateEventAsync(string eventId, string? summary, string? startAt, string? endAt, string? location, string? description, CancellationToken cancellationToken);
    Task<AgendaEventResult> DeleteEventAsync(string eventId, CancellationToken cancellationToken);
}

public sealed class CalendarAgendaService(
    ICalendarEventWriter calendarWriter,
    IBookingStore store,
    IRequestIdentityAccessor identityAccessor,
    TimeProvider timeProvider,
    ReportingOptions reportingOptions) : ICalendarAgendaService
{
    private readonly TimeZoneInfo _defaultTimeZone = TimeZoneInfo.FindSystemTimeZoneById(reportingOptions.TimeZone);

    public async Task<AgendaEventListResult> ListEventsAsync(string? timeMin, string? timeMax, int? maxResults, CancellationToken cancellationToken)
    {
        var (tenantId, settings, timeZone) = await ResolveTenantContextAsync(cancellationToken);
        var now = timeProvider.GetUtcNow();
        var min = ParseDateTimeOrDefault(timeMin, now);
        var max = ParseDateTimeOrDefault(timeMax, now.AddDays(30));
        if (max <= min)
            throw new ArgumentException("El fin del rango debe ser posterior al inicio.");

        var events = await calendarWriter.ListEventsAsync(
            new CalendarListInput(tenantId, settings?.CalendarId, min, max, maxResults ?? 25, timeZone.Id), cancellationToken);
        var items = events.Select(x => new AgendaEventItem(x.EventId, x.Summary, x.Location, x.StartAt, x.EndAt, x.HtmlLink, x.Status)).ToList();
        return new AgendaEventListResult(items, items.Count, timeZone.Id);
    }

    public async Task<AgendaEventResult> CreateEventAsync(string summary, string startAt, string endAt, string? location, string? description, CancellationToken cancellationToken)
    {
        var (tenantId, settings, timeZone) = await ResolveTenantContextAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(summary))
            throw new ArgumentException("El título del evento es obligatorio.");
        var start = ParseDateTime(startAt, nameof(startAt));
        var end = ParseDateTime(endAt, nameof(endAt));
        if (end <= start)
            throw new ArgumentException("El fin del evento debe ser posterior al inicio.");

        var created = await calendarWriter.CreateEventAsync(new CalendarEventInput(
            tenantId,
            summary.Trim(),
            location?.Trim() ?? string.Empty,
            description?.Trim() ?? string.Empty,
            start,
            end,
            timeZone.Id,
            CalendarId: settings?.CalendarId), cancellationToken);
        return new AgendaEventResult(created.EventId, created.HtmlLink ?? string.Empty, "Evento creado.");
    }

    public async Task<AgendaEventResult> UpdateEventAsync(string eventId, string? summary, string? startAt, string? endAt, string? location, string? description, CancellationToken cancellationToken)
    {
        var (tenantId, settings, timeZone) = await ResolveTenantContextAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(eventId))
            throw new ArgumentException("El id del evento es obligatorio.");
        if (summary is null && startAt is null && endAt is null && location is null && description is null)
            throw new ArgumentException("Proporciona al menos un campo a actualizar.");

        var updated = await calendarWriter.UpdateEventAsync(new CalendarUpdateInput(
            tenantId,
            settings?.CalendarId,
            eventId.Trim(),
            summary?.Trim(),
            location?.Trim(),
            description?.Trim(),
            startAt is null ? null : ParseDateTime(startAt, nameof(startAt)),
            endAt is null ? null : ParseDateTime(endAt, nameof(endAt)),
            timeZone.Id), cancellationToken);
        return new AgendaEventResult(updated.EventId, updated.HtmlLink ?? string.Empty, "Evento actualizado.");
    }

    public async Task<AgendaEventResult> DeleteEventAsync(string eventId, CancellationToken cancellationToken)
    {
        var (tenantId, settings, _) = await ResolveTenantContextAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(eventId))
            throw new ArgumentException("El id del evento es obligatorio.");

        await calendarWriter.DeleteEventAsync(new CalendarDeleteInput(tenantId, settings?.CalendarId, eventId.Trim()), cancellationToken);
        return new AgendaEventResult(eventId.Trim(), string.Empty, "Evento eliminado.");
    }

    private async Task<(Guid TenantId, TenantOperationalSettings? Settings, TimeZoneInfo TimeZone)> ResolveTenantContextAsync(CancellationToken cancellationToken)
    {
        var identity = identityAccessor.Current
            ?? throw new UnauthorizedAccessException("Authenticated role required.");
        if (identity.Role is not (ApiKeyRole.OwnerAdmin or ApiKeyRole.TenantAdmin) || identity.TenantId is null)
            throw new UnauthorizedAccessException("Required role: OwnerAdmin or TenantAdmin.");

        var settings = await store.GetTenantOperationalSettingsAsync(identity.TenantId.Value, cancellationToken);
        var timeZone = string.IsNullOrWhiteSpace(settings?.TimeZone)
            ? _defaultTimeZone
            : TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZone);
        return (identity.TenantId.Value, settings, timeZone);
    }

    private static DateTimeOffset ParseDateTime(string value, string field)
    {
        if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            return parsed;
        throw new ArgumentException($"El campo {field} debe ser fecha/hora ISO 8601 (p. ej. 2026-12-05T18:00:00-06:00).");
    }

    private static DateTimeOffset ParseDateTimeOrDefault(string? value, DateTimeOffset fallback) =>
        string.IsNullOrWhiteSpace(value)
            ? fallback
            : DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : fallback;
}
