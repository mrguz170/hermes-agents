namespace CoreBridge.Application.Booking;

public sealed record CalendarEventInput(
    Guid TenantId,
    string Summary,
    string Location,
    string Description,
    DateTimeOffset StartAt,
    DateTimeOffset EndAt,
    string TimeZoneId,
    decimal? Latitude = null,
    decimal? Longitude = null,
    string? CalendarId = null);

public sealed record CalendarEventResult(string EventId, string HtmlLink);

public sealed record CalendarEventInfo(
    string EventId,
    string Summary,
    string Location,
    string Description,
    DateTimeOffset StartAt,
    DateTimeOffset EndAt,
    string HtmlLink,
    string Status,
    bool IsAllDay = false);

public sealed record CalendarListInput(
    Guid TenantId,
    string? CalendarId,
    DateTimeOffset TimeMin,
    DateTimeOffset TimeMax,
    int MaxResults,
    string? TimeZoneId = null);

public sealed record CalendarUpdateInput(
    Guid TenantId,
    string? CalendarId,
    string EventId,
    string? Summary,
    string? Location,
    string? Description,
    DateTimeOffset? StartAt,
    DateTimeOffset? EndAt,
    string TimeZoneId);

public sealed record CalendarDeleteInput(
    Guid TenantId,
    string? CalendarId,
    string EventId);

public interface ICalendarEventWriter
{
    Task<CalendarEventResult> CreateEventAsync(CalendarEventInput input, CancellationToken cancellationToken);
    Task<IReadOnlyList<CalendarEventInfo>> ListEventsAsync(CalendarListInput input, CancellationToken cancellationToken);
    Task<CalendarEventResult> UpdateEventAsync(CalendarUpdateInput input, CancellationToken cancellationToken);
    Task DeleteEventAsync(CalendarDeleteInput input, CancellationToken cancellationToken);
}
