using System.Globalization;
using CoreBridge.Application.Authentication;
using CoreBridge.Application.Reporting;
using CoreBridge.Domain.Entities;
using CoreBridge.Domain.Enums;

namespace CoreBridge.Application.Booking;

public sealed class BookingService(
    IBookingStore store,
    IRequestIdentityAccessor identityAccessor,
    TimeProvider timeProvider,
    ReportingOptions reportingOptions,
    BookingOptions bookingOptions) : IBookingService
{
    private const string Currency = "MXN";
    private const string EstimateDisclaimer =
        "Cotización estimada y no vinculante. El apartado queda pendiente de gestión por un contacto autorizado.";

    private readonly TimeZoneInfo _timeZone = TimeZoneInfo.FindSystemTimeZoneById(reportingOptions.TimeZone);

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
            members.Select(x => new MusicianItem(x.Name, x.Role, x.Phone, x.IsAuthorizedContact)).ToList());
    }

    public async Task<AvailabilityResult> CheckAvailabilityAsync(string date, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenant();
        var eventDate = ParseDate(date, nameof(date));
        var blocked = await store.GetBlockedDateAsync(tenantId, eventDate, cancellationToken);
        return new AvailabilityResult(
            eventDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            blocked is null,
            blocked?.Reason);
    }

    public async Task<PreparedBooking> PrepareBookingAsync(PrepareBookingRequest request, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenant();
        var eventDate = ParseDate(request.EventDate, nameof(request.EventDate));
        var todayLocal = DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), _timeZone).DateTime);
        if (eventDate < todayLocal)
            throw new ArgumentException("La fecha del evento no puede estar en el pasado.");

        var services = await store.GetEventTypesAsync(tenantId, cancellationToken);
        var eventType = services.SingleOrDefault(x =>
            string.Equals(x.Code, request.EventType, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"Tipo de evento desconocido: '{request.EventType}'. Usa get_services para ver el catálogo.");

        var zone = await store.GetZoneSurchargeAsync(tenantId, request.Zone.Trim().ToLowerInvariant(), cancellationToken)
            ?? throw new ArgumentException($"Zona desconocida: '{request.Zone}'.");

        if (await store.GetBlockedDateAsync(tenantId, eventDate, cancellationToken) is { } blocked)
            throw new ArgumentException($"La fecha {eventDate:yyyy-MM-dd} no está disponible ({blocked.Reason ?? "fecha apartada"}).");

        if (string.IsNullOrWhiteSpace(request.City))
            throw new ArgumentException("La ciudad del evento es obligatoria.");
        if (string.IsNullOrWhiteSpace(request.RequesterName))
            throw new ArgumentException("El nombre del solicitante es obligatorio.");
        if (string.IsNullOrWhiteSpace(request.RequesterContact))
            throw new ArgumentException("El contacto del solicitante (teléfono o correo) es obligatorio.");

        var surcharge = Math.Round(eventType.BasePriceMxn * zone.Percent / 100m, 2, MidpointRounding.AwayFromZero);
        var total = eventType.BasePriceMxn + surcharge;
        var now = timeProvider.GetUtcNow();
        var expiresAt = now.AddMinutes(bookingOptions.DraftTtlMinutes);

        var draft = new BookingDraft
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Folio = NewFolio(tenantId, eventDate, now),
            ConfirmationCode = Random.Shared.Next(1000, 10000).ToString(CultureInfo.InvariantCulture),
            EventTypeCode = eventType.Code,
            EventTypeName = eventType.Name,
            EventDate = eventDate,
            ZoneCode = zone.Code,
            ZoneName = zone.Name,
            City = request.City.Trim(),
            RequesterName = request.RequesterName.Trim(),
            RequesterContact = request.RequesterContact.Trim(),
            BasePriceMxn = eventType.BasePriceMxn,
            SurchargePercent = zone.Percent,
            SurchargeAmountMxn = surcharge,
            EstimatedTotalMxn = total,
            Status = BookingDraftStatus.Pending,
            ExpiresAt = expiresAt
        };
        await store.SaveDraftAsync(draft, cancellationToken);

        return new PreparedBooking(
            draft.Folio,
            draft.ConfirmationCode,
            draft.EventTypeName,
            draft.EventDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            draft.City,
            draft.ZoneName,
            draft.BasePriceMxn,
            draft.SurchargePercent,
            draft.SurchargeAmountMxn,
            draft.EstimatedTotalMxn,
            Currency,
            expiresAt.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture),
            bookingOptions.DraftTtlMinutes,
            EstimateDisclaimer);
    }

    public async Task<ConfirmedBooking> ConfirmBookingAsync(string folio, string confirmationCode, CancellationToken cancellationToken)
    {
        var tenantId = RequireTenant();
        if (string.IsNullOrWhiteSpace(folio))
            throw new ArgumentException("El folio es obligatorio.");
        if (string.IsNullOrWhiteSpace(confirmationCode))
            throw new ArgumentException("El código de confirmación es obligatorio.");

        var normalizedFolio = folio.Trim().ToUpperInvariant();
        if (await store.FindEventRequestByFolioAsync(tenantId, normalizedFolio, cancellationToken) is { } existing)
            return ToConfirmed(existing, alreadyConfirmed: true);

        var draft = await store.FindDraftByFolioAsync(tenantId, normalizedFolio, cancellationToken)
            ?? throw new ArgumentException($"No existe un borrador con folio '{normalizedFolio}'.");
        if (!string.Equals(draft.ConfirmationCode, confirmationCode.Trim(), StringComparison.Ordinal))
            throw new ArgumentException("El código de confirmación no coincide con el folio.");

        var now = timeProvider.GetUtcNow();
        if (draft.Status == BookingDraftStatus.Confirmed)
            throw new ArgumentException("El borrador ya fue confirmado pero no se encontró el apartado. Contacta soporte.");
        if (draft.Status == BookingDraftStatus.Expired || draft.ExpiresAt <= now)
        {
            draft.Status = BookingDraftStatus.Expired;
            await store.SaveDraftAsync(draft, cancellationToken);
            throw new ArgumentException("La cotización expiró. Genera una nueva con prepare_booking.");
        }

        var request = new EventRequest
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Folio = draft.Folio,
            EventTypeName = draft.EventTypeName,
            EventDate = draft.EventDate,
            ZoneCode = draft.ZoneCode,
            City = draft.City,
            RequesterName = draft.RequesterName,
            RequesterContact = draft.RequesterContact,
            EstimatedTotalMxn = draft.EstimatedTotalMxn,
            Status = EventRequestStatus.PendingGestion,
            ConfirmedAt = now
        };
        var operation = new Operation
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Type = OperationType.Booking,
            Status = OperationStatus.Completed,
            Total = draft.EstimatedTotalMxn,
            Currency = Currency,
            OccurredAt = now,
            IsSynthetic = false
        };

        await store.ConfirmAsync(draft, request, operation, cancellationToken);
        return ToConfirmed(request, alreadyConfirmed: false);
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

    private static string NewFolio(Guid tenantId, DateOnly eventDate, DateTimeOffset now)
    {
        var tenantTag = Convert.ToHexString(BitConverter.GetBytes(tenantId.GetHashCode()))[..2];
        var suffix = Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
        return $"BK-{eventDate:yyyyMMdd}-{tenantTag}{suffix}";
    }

    private static ConfirmedBooking ToConfirmed(EventRequest request, bool alreadyConfirmed) => new(
        request.Folio,
        request.EventTypeName,
        request.EventDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        request.City,
        request.EstimatedTotalMxn,
        Currency,
        request.Status.ToString(),
        request.ConfirmedAt.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture),
        alreadyConfirmed,
        EstimateDisclaimer);
}
