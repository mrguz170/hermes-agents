using CoreBridge.Application.Authentication;
using CoreBridge.Application.Reporting;

namespace CoreBridge.Application.Booking;

public sealed class BookingService(
    IBookingStore store,
    ICalendarEventWriter calendarWriter,
    IPermissionAuthorizer permissionAuthorizer,
    ReportingOptions reportingOptions) : IBookingService
{
    private const string Currency = "MXN";
    private readonly TimeZoneInfo _defaultTimeZone = TimeZoneInfo.FindSystemTimeZoneById(reportingOptions.TimeZone);

    public async Task<ServiceCatalogResult> GetServicesAsync(CancellationToken cancellationToken)
    {
        var tenantId = await permissionAuthorizer.RequireTenantPermissionAsync("catalog.services.read", cancellationToken);
        var services = await store.GetEventTypesAsync(tenantId, cancellationToken);
        return new ServiceCatalogResult(Currency,
            services.Select(x => new ServiceCatalogItem(
                x.Code, x.Name, x.Description, x.IncludesText, x.BasePriceMxn, x.DurationMinutes)).ToList());
    }

    public async Task<MusicianListResult> GetMusiciansAsync(CancellationToken cancellationToken)
    {
        var tenantId = await permissionAuthorizer.RequireTenantPermissionAsync("catalog.musicians.read", cancellationToken);
        var members = await store.GetMusiciansAsync(tenantId, cancellationToken);
        return new MusicianListResult(
            members.Select(x => new MusicianItem(x.Name, x.Role, x.Phone ?? string.Empty, x.IsAuthorizedContact)).ToList());
    }

    public async Task<AvailabilityResult> CheckAvailabilityAsync(string date, string startTime, string endTime, CancellationToken cancellationToken)
    {
        var tenantId = await permissionAuthorizer.RequireTenantPermissionAsync("booking.availability.read", cancellationToken);
        var settings = await store.GetTenantOperationalSettingsAsync(tenantId, cancellationToken);
        var timeZone = ResolveTimeZone(settings?.TimeZone);
        var (startAt, endAt, dayStartAt, dayEndAt) = CalendarAvailability.ParseWindow(date, startTime, endTime, timeZone);
        var hasConflict = await CalendarAvailability.HasConflictAsync(
            calendarWriter, tenantId, settings?.CalendarId, timeZone.Id, dayStartAt, dayEndAt, startAt, endAt, cancellationToken);
        return new AvailabilityResult(
            date,
            !hasConflict,
            hasConflict ? "El horario solicitado está ocupado en Calendar." : string.Empty);
    }

    private TimeZoneInfo ResolveTimeZone(string? tenantTimeZone) =>
        string.IsNullOrWhiteSpace(tenantTimeZone)
            ? _defaultTimeZone
            : TimeZoneInfo.FindSystemTimeZoneById(tenantTimeZone);
}
