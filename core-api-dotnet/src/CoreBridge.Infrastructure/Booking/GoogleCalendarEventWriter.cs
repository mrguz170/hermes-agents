using System.Globalization;
using CoreBridge.Application.Booking;
using CoreBridge.Application.Calendar;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Calendar.v3;
using Google.Apis.Calendar.v3.Data;
using Google.Apis.Services;
using Microsoft.Extensions.Logging;

namespace CoreBridge.Infrastructure.Booking;

public sealed class GoogleCalendarOptions
{
    public string ServiceAccountJson { get; set; } = string.Empty;
    public string ServiceAccountJsonPath { get; set; } = string.Empty;
    public string CalendarId { get; set; } = string.Empty;
}

public sealed class GoogleCalendarEventWriter(GoogleCalendarOptions options, ILogger<GoogleCalendarEventWriter> logger) : ICalendarEventWriter
{
    public async Task<CalendarEventResult> CreateEventAsync(CalendarEventInput input, CancellationToken cancellationToken)
    {
        var service = await BuildServiceAsync(cancellationToken);
        var calendarId = ResolveCalendarId(input.TenantId, input.CalendarId);

        var description = input.Description;
        var location = input.Location;
        if (input.Latitude is not null && input.Longitude is not null)
        {
            var lat = input.Latitude.Value.ToString("0.#######", System.Globalization.CultureInfo.InvariantCulture);
            var lng = input.Longitude.Value.ToString("0.#######", System.Globalization.CultureInfo.InvariantCulture);
            location = $"{lat},{lng} — {input.Location}";
            description += $"\nUbicación exacta: https://maps.google.com/?q={lat},{lng}";
        }

        var newEvent = new Event
        {
            Summary = input.Summary,
            Location = location,
            Description = description,
            Start = new EventDateTime { DateTimeDateTimeOffset = input.StartAt, TimeZone = input.TimeZoneId },
            End = new EventDateTime { DateTimeDateTimeOffset = input.EndAt, TimeZone = input.TimeZoneId }
        };

        var created = await service.Events.Insert(newEvent, calendarId).ExecuteAsync(cancellationToken);
        return new CalendarEventResult(created.Id, created.HtmlLink ?? string.Empty);
    }

    public async Task<IReadOnlyList<CalendarEventInfo>> ListEventsAsync(CalendarListInput input, CancellationToken cancellationToken)
    {
        var service = await BuildServiceAsync(cancellationToken);
        var calendarId = ResolveCalendarId(input.TenantId, input.CalendarId);

        var request = service.Events.List(calendarId);
        request.TimeMinDateTimeOffset = input.TimeMin;
        request.TimeMaxDateTimeOffset = input.TimeMax;
        request.MaxResults = Math.Clamp(input.MaxResults, 1, 100);
        request.SingleEvents = true;
        request.OrderBy = EventsResource.ListRequest.OrderByEnum.StartTime;

        var events = await request.ExecuteAsync(cancellationToken);
        return (events.Items ?? [])
            .Select(x => new CalendarEventInfo(
                x.Id ?? string.Empty,
                x.Summary ?? "(sin título)",
                x.Location ?? string.Empty,
                x.Description ?? string.Empty,
                ResolveEventTime(x.Start, input.TimeZoneId),
                ResolveEventTime(x.End, input.TimeZoneId),
                x.HtmlLink ?? string.Empty,
                x.Status ?? "confirmed",
                !string.IsNullOrWhiteSpace(x.Start?.Date)))
            .ToList();
    }

    public async Task<CalendarEventResult> UpdateEventAsync(CalendarUpdateInput input, CancellationToken cancellationToken)
    {
        var service = await BuildServiceAsync(cancellationToken);
        var calendarId = ResolveCalendarId(input.TenantId, input.CalendarId);

        var existing = await service.Events.Get(calendarId, input.EventId).ExecuteAsync(cancellationToken);
        if (input.Summary is not null) existing.Summary = input.Summary;
        if (input.Location is not null) existing.Location = input.Location;
        if (input.Description is not null) existing.Description = input.Description;
        if (input.StartAt is not null)
            existing.Start = new EventDateTime { DateTimeDateTimeOffset = input.StartAt.Value, TimeZone = input.TimeZoneId };
        if (input.EndAt is not null)
            existing.End = new EventDateTime { DateTimeDateTimeOffset = input.EndAt.Value, TimeZone = input.TimeZoneId };

        var updated = await service.Events.Update(existing, calendarId, input.EventId).ExecuteAsync(cancellationToken);
        return new CalendarEventResult(updated.Id, updated.HtmlLink ?? string.Empty);
    }

    public async Task DeleteEventAsync(CalendarDeleteInput input, CancellationToken cancellationToken)
    {
        var service = await BuildServiceAsync(cancellationToken);
        var calendarId = ResolveCalendarId(input.TenantId, input.CalendarId);
        await service.Events.Delete(calendarId, input.EventId).ExecuteAsync(cancellationToken);
    }

    internal static DateTimeOffset ResolveEventTime(EventDateTime? eventTime, string? fallbackTimeZoneId)
    {
        if (eventTime?.DateTimeDateTimeOffset is { } dateTime)
            return dateTime;
        if (!DateOnly.TryParseExact(eventTime?.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var allDayDate))
            return DateTimeOffset.UnixEpoch;

        var localMidnight = allDayDate.ToDateTime(TimeOnly.MinValue);
        var offset = (ResolveTimeZone(eventTime?.TimeZone) ?? ResolveTimeZone(fallbackTimeZoneId))?.GetUtcOffset(localMidnight) ?? TimeSpan.Zero;
        return new DateTimeOffset(localMidnight, offset);
    }

    private static TimeZoneInfo? ResolveTimeZone(string? timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
            return null;
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            return null;
        }
        catch (InvalidTimeZoneException)
        {
            return null;
        }
    }

    private string ResolveCalendarId(Guid tenantId, string? tenantCalendarId)
    {
        var resolution = CalendarIdResolver.Resolve(tenantId, tenantCalendarId, options.CalendarId, out var calendarId);
        switch (resolution)
        {
            case CalendarResolution.TenantCalendar:
                return calendarId!;
            case CalendarResolution.PlatformFallback:
                logger.LogInformation("calendar_fallback_used: tenant {TenantId} (tenant-zero) sin calendar_id propio; usando calendario global de respaldo", tenantId);
                return calendarId!;
            default:
                logger.LogWarning("calendar_missing: tenant {TenantId} sin calendar_id propio y sin derecho a fallback global; operación de Calendar rechazada", tenantId);
                throw new InvalidOperationException("El tenant no tiene CalendarId configurado y no tiene derecho al calendario global de respaldo (solo aplica para la plataforma). Configura calendar_id en cat_tenants.");
        }
    }

    private async Task<CalendarService> BuildServiceAsync(CancellationToken cancellationToken)
    {
        var json = options.ServiceAccountJson;
        if (string.IsNullOrWhiteSpace(json) && !string.IsNullOrWhiteSpace(options.ServiceAccountJsonPath))
        {
            if (!File.Exists(options.ServiceAccountJsonPath))
                throw new InvalidOperationException($"GoogleCalendar:ServiceAccountJsonPath no existe: {options.ServiceAccountJsonPath}");
            json = await File.ReadAllTextAsync(options.ServiceAccountJsonPath, cancellationToken);
        }
        if (string.IsNullOrWhiteSpace(json))
            throw new InvalidOperationException("GoogleCalendar:ServiceAccountJson/ServiceAccountJsonPath no está configurado; no se puede operar Calendar.");

        var credential = CredentialFactory.FromJson<ServiceAccountCredential>(json)
            .ToGoogleCredential()
            .CreateScoped(CalendarService.Scope.Calendar);
        return new CalendarService(new BaseClientService.Initializer
        {
            HttpClientInitializer = credential,
            ApplicationName = "Hermes CoreBridge"
        });
    }
}
