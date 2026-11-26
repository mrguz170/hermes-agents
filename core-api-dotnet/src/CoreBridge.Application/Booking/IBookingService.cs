using CoreBridge.Domain.Entities;
using CoreBridge.Domain.Enums;

namespace CoreBridge.Application.Booking;

public interface IBookingService
{
    Task<ServiceCatalogResult> GetServicesAsync(CancellationToken cancellationToken);
    Task<AvailabilityResult> CheckAvailabilityAsync(string date, CancellationToken cancellationToken);
    Task<PreparedBooking> PrepareBookingAsync(PrepareBookingRequest request, CancellationToken cancellationToken);
    Task<ConfirmedBooking> ConfirmBookingAsync(string folio, string confirmationCode, CancellationToken cancellationToken);
    Task<MusicianListResult> GetMusiciansAsync(CancellationToken cancellationToken);
}

public sealed record PrepareBookingRequest(
    string EventType,
    string EventDate,
    string Zone,
    string City,
    string RequesterName,
    string RequesterContact);

public interface IBookingStore
{
    Task<IReadOnlyList<EventType>> GetEventTypesAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Musician>> GetMusiciansAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<ZoneSurcharge?> GetZoneSurchargeAsync(Guid tenantId, string code, CancellationToken cancellationToken);
    Task<BlockedDate?> GetBlockedDateAsync(Guid tenantId, DateOnly date, CancellationToken cancellationToken);
    Task<BookingDraft?> FindDraftByFolioAsync(Guid tenantId, string folio, CancellationToken cancellationToken);
    Task<TenantBranding?> GetTenantBrandingAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<EventRequest?> FindEventRequestByFolioAsync(Guid tenantId, string folio, CancellationToken cancellationToken);
    Task SaveDraftAsync(BookingDraft draft, CancellationToken cancellationToken);
    Task ConfirmAsync(BookingDraft draft, EventRequest request, Operation operation, CancellationToken cancellationToken);
    Task<IReadOnlyList<BookingDraft>> GetDraftsByStatusAsync(Guid tenantId, BookingDraftStatus status, CancellationToken cancellationToken);
    Task<IReadOnlyList<EventRequest>> GetEventRequestsByStatusAsync(Guid tenantId, EventRequestStatus status, CancellationToken cancellationToken);
    Task AcceptQuoteAsync(BookingDraft draft, EventRequest request, CancellationToken cancellationToken);
    Task ConfirmCalendarAsync(EventRequest request, Operation operation, CancellationToken cancellationToken);
    Task SaveEventRequestAsync(EventRequest request, CancellationToken cancellationToken);
}
