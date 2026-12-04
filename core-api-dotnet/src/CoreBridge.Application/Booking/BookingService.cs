using CoreBridge.Application.Authentication;
using CoreBridge.Application.Reporting;
using CoreBridge.Domain.Enums;

namespace CoreBridge.Application.Booking;

public sealed class BookingService(
    IBookingStore store,
    ICalendarEventWriter calendarWriter,
    IRequestIdentityAccessor identityAccessor,
    ReportingOptions reportingOptions) : IBookingService
{
    private const string Currency = "MXN";
    private readonly TimeZoneInfo _defaultTimeZone = TimeZoneInfo.FindSystemTimeZoneById(reportingOptions.TimeZone);

    public async Task<ServiceCatalogResult> GetServicesAsync(CancellationToken cancellationToken)
    {
        var tenantId = RequireTenant();
        var services = await store.GetEventTypesAsync(tenantId, cancellationToken);
        return new ServiceCatalogResult(Currency,
            services.Select(x => new ServiceCatalogItem(
                x.Code, x.Name, x.Description, x.IncludesText, x.BasePriceMxn, x.DurationMinutes)).ToList());
    }

    public async Task<MusicianListResult> GetMusiciansAsync(CancellationToken cancellationToken)
    {
        var tenantId = RequireTenant();
        var members = await store.GetMusiciansAsync(tenantId, cancellationToken);
        return new MusicianListResult(
            members.Select(x => new MusicianItem(x.Name, x.Role, x.Phone ?? string.Empty, x.IsAuthorizedContact)).ToList());
    }

    public async Task<AvailabilityResult> CheckAvailabilityAsync(string date, string startTime, string endTime, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenant();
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

    private Guid RequireTenant()
    {
        var identity = identityAccessor.Current
            ?? throw new UnauthorizedAccessException("TenantAgent role required.");
        if (identity.Role != ApiKeyRole.TenantAgent || identity.TenantId is null)
            throw new UnauthorizedAccessException("TenantAgent role required.");
        return identity.TenantId.Value;
    }

    private TimeZoneInfo ResolveTimeZone(string? tenantTimeZone) =>
        string.IsNullOrWhiteSpace(tenantTimeZone)
            ? _defaultTimeZone
            : TimeZoneInfo.FindSystemTimeZoneById(tenantTimeZone);
}
