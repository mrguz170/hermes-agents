namespace CoreBridge.Application.Booking;

public sealed record CalendarEventInput(
    string Summary,
    string Location,
    string Description,
    DateTimeOffset StartAt,
    DateTimeOffset EndAt,
    string TimeZoneId,
    decimal? Latitude = null,
    decimal? Longitude = null,
    string? CalendarId = null);

public sealed record CalendarEventResult(string EventId, string? HtmlLink);

public interface ICalendarEventWriter
{
    Task<CalendarEventResult> CreateEventAsync(CalendarEventInput input, CancellationToken cancellationToken);
}
