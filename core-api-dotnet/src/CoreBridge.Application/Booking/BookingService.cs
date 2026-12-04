using System.Globalization;
using CoreBridge.Application.Authentication;
using CoreBridge.Domain.Enums;

namespace CoreBridge.Application.Booking;

public sealed class BookingService(
    IBookingStore store,
    IRequestIdentityAccessor identityAccessor) : IBookingService
{
    private const string Currency = "MXN";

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

    public async Task<AvailabilityResult> CheckAvailabilityAsync(string date, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenant();
        var eventDate = ParseDate(date, nameof(date));
        var blocked = await store.GetBlockedDateAsync(tenantId, eventDate, cancellationToken);
        return new AvailabilityResult(
            eventDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            blocked is null,
            blocked?.Reason ?? string.Empty);
    }

    private Guid RequireTenant()
    {
        var identity = identityAccessor.Current
            ?? throw new UnauthorizedAccessException("TenantAgent role required.");
        if (identity.Role != ApiKeyRole.TenantAgent || identity.TenantId is null)
            throw new UnauthorizedAccessException("TenantAgent role required.");
        return identity.TenantId.Value;
    }

    private static DateOnly ParseDate(string value, string paramName)
    {
        if (DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return date;
        throw new ArgumentException("La fecha debe usar formato yyyy-MM-dd.", paramName);
    }
}
