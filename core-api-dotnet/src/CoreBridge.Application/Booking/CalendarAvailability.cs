using System.Globalization;
using ModelContextProtocol;

namespace CoreBridge.Application.Booking;

public static class CalendarAvailability
{
    public static (DateTimeOffset StartAt, DateTimeOffset EndAt, DateTimeOffset DayStartAt, DateTimeOffset DayEndAt) ParseWindow(
        string date,
        string startTime,
        string endTime,
        TimeZoneInfo timeZone)
    {
        var eventDate = ParseDate(date);
        var start = ParseTime(startTime, nameof(startTime));
        var end = ParseTime(endTime, nameof(endTime));
        var startAt = ToOffset(eventDate, start, timeZone);
        var endAt = ToOffset(eventDate, end, timeZone);
        if (endAt <= startAt)
            throw new McpException("La hora de fin debe ser posterior a la hora de inicio.");

        var dayStartAt = ToOffset(eventDate, TimeOnly.MinValue, timeZone);
        var dayEndAt = ToOffset(eventDate.AddDays(1), TimeOnly.MinValue, timeZone);
        return (startAt.ToUniversalTime(), endAt.ToUniversalTime(), dayStartAt.ToUniversalTime(), dayEndAt.ToUniversalTime());
    }

    public static async Task<bool> HasConflictAsync(
        ICalendarEventWriter calendarWriter,
        Guid tenantId,
        string? calendarId,
        string? timeZoneId,
        DateTimeOffset dayStartAt,
        DateTimeOffset dayEndAt,
        DateTimeOffset startAt,
        DateTimeOffset endAt,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(calendarId))
            throw new McpException("El tenant no tiene calendar_id configurado; la disponibilidad no puede consultarse en Google Calendar.");

        var events = await calendarWriter.ListEventsAsync(
            new CalendarListInput(tenantId, calendarId, dayStartAt, dayEndAt, 100, timeZoneId),
            cancellationToken);
        return HasConflict(events, startAt, endAt);
    }

    public static bool HasConflict(IEnumerable<CalendarEventInfo> events, DateTimeOffset startAt, DateTimeOffset endAt) =>
        events.Any(x => !string.Equals(x.Status, "cancelled", StringComparison.OrdinalIgnoreCase)
            && x.EndAt > startAt
            && x.StartAt < endAt);

    private static DateTimeOffset ToOffset(DateOnly date, TimeOnly time, TimeZoneInfo timeZone)
    {
        var local = date.ToDateTime(time);
        return new DateTimeOffset(local, timeZone.GetUtcOffset(local));
    }

    private static DateOnly ParseDate(string value)
    {
        if (DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return date;
        throw new McpException("La fecha debe usar formato yyyy-MM-dd.");
    }

    private static TimeOnly ParseTime(string value, string paramName)
    {
        if (TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            return time;
        throw new McpException($"La hora debe usar formato HH:mm (24 h). Campo: {paramName}.");
    }
}
