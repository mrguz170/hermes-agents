using CoreBridge.Application.Booking;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Calendar.v3;
using Google.Apis.Calendar.v3.Data;
using Google.Apis.Services;

namespace CoreBridge.Infrastructure.Booking;

public sealed class GoogleCalendarOptions
{
    public string ServiceAccountJson { get; set; } = string.Empty;
    public string CalendarId { get; set; } = string.Empty;
}

public sealed class GoogleCalendarEventWriter(GoogleCalendarOptions options) : ICalendarEventWriter
{
    public async Task<CalendarEventResult> CreateEventAsync(CalendarEventInput input, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.ServiceAccountJson))
            throw new InvalidOperationException("GoogleCalendar:ServiceAccountJson no está configurado; no se puede crear el evento en Calendar.");
        if (string.IsNullOrWhiteSpace(options.CalendarId))
            throw new InvalidOperationException("GoogleCalendar:CalendarId no está configurado; no se puede crear el evento en Calendar.");

        var credential = CredentialFactory.FromJson<ServiceAccountCredential>(options.ServiceAccountJson)
            .ToGoogleCredential()
            .CreateScoped(CalendarService.Scope.Calendar);
        var service = new CalendarService(new BaseClientService.Initializer
        {
            HttpClientInitializer = credential,
            ApplicationName = "Hermes CoreBridge"
        });

        var newEvent = new Event
        {
            Summary = input.Summary,
            Location = input.Location,
            Description = input.Description,
            Start = new EventDateTime { DateTimeDateTimeOffset = input.StartAt, TimeZone = input.TimeZoneId },
            End = new EventDateTime { DateTimeDateTimeOffset = input.EndAt, TimeZone = input.TimeZoneId }
        };

        var created = await service.Events.Insert(newEvent, options.CalendarId).ExecuteAsync(cancellationToken);
        return new CalendarEventResult(created.Id, created.HtmlLink);
    }
}
