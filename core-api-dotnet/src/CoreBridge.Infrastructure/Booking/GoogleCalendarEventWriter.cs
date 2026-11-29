using CoreBridge.Application.Booking;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Calendar.v3;
using Google.Apis.Calendar.v3.Data;
using Google.Apis.Services;

namespace CoreBridge.Infrastructure.Booking;

public sealed class GoogleCalendarOptions
{
    public string ServiceAccountJson { get; set; } = string.Empty;
    public string ServiceAccountJsonPath { get; set; } = string.Empty;
    public string CalendarId { get; set; } = string.Empty;
}

public sealed class GoogleCalendarEventWriter(GoogleCalendarOptions options) : ICalendarEventWriter
{
    public async Task<CalendarEventResult> CreateEventAsync(CalendarEventInput input, CancellationToken cancellationToken)
    {
        var json = options.ServiceAccountJson;
        if (string.IsNullOrWhiteSpace(json) && !string.IsNullOrWhiteSpace(options.ServiceAccountJsonPath))
        {
            if (!File.Exists(options.ServiceAccountJsonPath))
                throw new InvalidOperationException($"GoogleCalendar:ServiceAccountJsonPath no existe: {options.ServiceAccountJsonPath}");
            json = await File.ReadAllTextAsync(options.ServiceAccountJsonPath, cancellationToken);
        }
        if (string.IsNullOrWhiteSpace(json))
            throw new InvalidOperationException("GoogleCalendar:ServiceAccountJson/ServiceAccountJsonPath no está configurado; no se puede crear el evento en Calendar.");
        var calendarId = !string.IsNullOrWhiteSpace(input.CalendarId) ? input.CalendarId : options.CalendarId;
        if (string.IsNullOrWhiteSpace(calendarId))
            throw new InvalidOperationException("El tenant no tiene CalendarId propio y GoogleCalendar:CalendarId no está configurado como fallback; no se puede crear el evento en Calendar.");

        var credential = CredentialFactory.FromJson<ServiceAccountCredential>(json)
            .ToGoogleCredential()
            .CreateScoped(CalendarService.Scope.Calendar);
        var service = new CalendarService(new BaseClientService.Initializer
        {
            HttpClientInitializer = credential,
            ApplicationName = "Hermes CoreBridge"
        });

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
        return new CalendarEventResult(created.Id, created.HtmlLink);
    }
}
