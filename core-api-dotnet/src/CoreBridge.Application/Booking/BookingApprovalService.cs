using System.Globalization;
using CoreBridge.Application.Auditing;
using CoreBridge.Application.Authentication;
using CoreBridge.Application.Reporting;
using CoreBridge.Domain.Entities;
using CoreBridge.Domain.Enums;

namespace CoreBridge.Application.Booking;

public sealed class BookingApprovalService(
    IBookingStore store,
    ICalendarEventWriter calendarWriter,
    IRequestIdentityAccessor identityAccessor,
    IAuditActor auditActor,
    TimeProvider timeProvider,
    ReportingOptions reportingOptions,
    BookingOptions bookingOptions) : IBookingApprovalService
{
    private const string Currency = "MXN";

    private readonly TimeZoneInfo _timeZone = TimeZoneInfo.FindSystemTimeZoneById(reportingOptions.TimeZone);

    public async Task<SubmittedBookingRequest> SubmitBookingRequestAsync(SubmitBookingRequestInput input, CancellationToken cancellationToken)
    {
        var tenantId = RequireRole(ApiKeyRole.TenantAgent);
        var tenantSettings = await store.GetTenantOperationalSettingsAsync(tenantId, cancellationToken);
        var timeZone = ResolveTimeZone(tenantSettings?.TimeZone);
        var eventDate = ParseDate(input.EventDate);
        var (startAt, endAt) = ParseWindow(input.EventDate, input.StartTime, input.EndTime, timeZone);

        var now = timeProvider.GetUtcNow();
        if (startAt <= now)
            throw new ArgumentException("El inicio del evento debe estar en el futuro.");

        var services = await store.GetEventTypesAsync(tenantId, cancellationToken);
        var eventType = services.SingleOrDefault(x =>
            string.Equals(x.Code, input.EventType, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"Tipo de evento desconocido: '{input.EventType}'. Usa get_services para ver el catálogo.");

        var zone = await store.GetZoneSurchargeAsync(tenantId, input.Zone.Trim().ToLowerInvariant(), cancellationToken)
            ?? throw new ArgumentException($"Zona desconocida: '{input.Zone}'.");

        if (await store.GetBlockedDateAsync(tenantId, eventDate, cancellationToken) is { } blocked)
            throw new ArgumentException($"La fecha {eventDate:yyyy-MM-dd} no está disponible ({blocked.Reason ?? "fecha apartada"}).");

        if ((input.Latitude is null) != (input.Longitude is null))
            throw new ArgumentException("Latitud y longitud deben proporcionarse juntas o no proporcionarse.");
        if (input.Latitude is < -90m or > 90m)
            throw new ArgumentException("La latitud debe estar entre -90 y 90.");
        if (input.Longitude is < -180m or > 180m)
            throw new ArgumentException("La longitud debe estar entre -180 y 180.");
        if (input.AttendanceEstimate is < 1 or > 100000)
            throw new ArgumentException("El aforo estimado debe estar entre 1 y 100000 personas.");

        RequireText(input.City, "La ciudad del evento es obligatoria.");
        RequireText(input.VenueName, "El nombre del salón o ubicación es obligatorio.");
        RequireText(input.VenueAddress, "La dirección del evento es obligatoria.");
        RequireText(input.RequesterName, "El nombre del solicitante es obligatorio.");
        RequireText(input.RequesterContact, "El contacto del solicitante (teléfono o correo) es obligatorio.");

        var surcharge = Math.Round(eventType.BasePriceMxn * zone.Percent / 100m, 2, MidpointRounding.AwayFromZero);
        var total = eventType.BasePriceMxn + surcharge;

        var draft = new BookingDraft
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Folio = NewFolio(eventDate),
            ConfirmationCode = NewCode(),
            EventTypeCode = eventType.Code,
            EventTypeName = eventType.Name,
            EventDate = eventDate,
            EventStartAt = startAt,
            EventEndAt = endAt,
            ZoneCode = zone.Code,
            ZoneName = zone.Name,
            City = input.City.Trim(),
            VenueName = input.VenueName.Trim(),
            VenueAddress = input.VenueAddress.Trim(),
            Latitude = input.Latitude,
            Longitude = input.Longitude,
            AttendanceEstimate = input.AttendanceEstimate,
            RequesterName = input.RequesterName.Trim(),
            RequesterContact = input.RequesterContact.Trim(),
            BasePriceMxn = eventType.BasePriceMxn,
            SurchargePercent = zone.Percent,
            SurchargeAmountMxn = surcharge,
            EstimatedTotalMxn = total,
            Status = BookingDraftStatus.PendingOwnerReview,
            ExpiresAt = now
        };
        await store.SaveDraftAsync(draft, cancellationToken);

        return new SubmittedBookingRequest(
            draft.Folio,
            draft.EventTypeName,
            FormatDate(eventDate),
            FormatTime(startAt, timeZone),
            FormatTime(endAt, timeZone),
            draft.City,
            draft.VenueName,
            draft.Status.ToString(),
            "Solicitud registrada. La comitiva la revisará antes de compartir una cotización.");
    }

    public async Task<PendingQuoteListResult> GetPendingQuoteRequestsAsync(CancellationToken cancellationToken)
    {
        var tenantId = RequireRole(ApiKeyRole.TenantAdmin);
        var tenantSettings = await store.GetTenantOperationalSettingsAsync(tenantId, cancellationToken);
        var timeZone = ResolveTimeZone(tenantSettings?.TimeZone);
        var drafts = await store.GetDraftsByStatusAsync(tenantId, BookingDraftStatus.PendingOwnerReview, cancellationToken);
        return new PendingQuoteListResult(drafts.Select(x => ToPendingQuoteItem(x, timeZone)).ToList());
    }

    public async Task<ApprovedQuoteResult> ApproveQuoteRequestAsync(string folio, decimal? adjustedTotalMxn, string? notes, CancellationToken cancellationToken)
    {
        var tenantId = RequireRole(ApiKeyRole.TenantAdmin);
        var tenantSettings = await store.GetTenantOperationalSettingsAsync(tenantId, cancellationToken);
        var timeZone = ResolveTimeZone(tenantSettings?.TimeZone);
        var draft = await FindDraftAsync(tenantId, folio, cancellationToken);

        if (draft.Status == BookingDraftStatus.QuoteApproved)
            return ToApproved(draft, alreadyReviewed: true, timeZone);
        if (draft.Status != BookingDraftStatus.PendingOwnerReview)
            throw new ArgumentException($"La solicitud '{draft.Folio}' no está pendiente de revisión (estado actual: {draft.Status}).");
        if (adjustedTotalMxn is <= 0m)
            throw new ArgumentException("El monto ajustado debe ser mayor a cero.");

        var now = timeProvider.GetUtcNow();
        draft.Status = BookingDraftStatus.QuoteApproved;
        draft.ApprovedTotalMxn = adjustedTotalMxn ?? draft.EstimatedTotalMxn;
        draft.ApprovalNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        draft.ReviewedAt = now;
        draft.ReviewedBy = auditActor.Name;
        draft.ExpiresAt = now.AddMinutes(bookingOptions.DraftTtlMinutes);
        await store.SaveDraftAsync(draft, cancellationToken);
        return ToApproved(draft, alreadyReviewed: false, timeZone);
    }

    public async Task<RejectedQuoteResult> RejectQuoteRequestAsync(string folio, string? notes, CancellationToken cancellationToken)
    {
        var tenantId = RequireRole(ApiKeyRole.TenantAdmin);
        var draft = await FindDraftAsync(tenantId, folio, cancellationToken);

        if (draft.Status == BookingDraftStatus.QuoteRejected)
            return new RejectedQuoteResult(draft.Folio, draft.Status.ToString(), draft.ApprovalNotes ?? string.Empty, true);
        if (draft.Status != BookingDraftStatus.PendingOwnerReview)
            throw new ArgumentException($"La solicitud '{draft.Folio}' no está pendiente de revisión (estado actual: {draft.Status}).");

        draft.Status = BookingDraftStatus.QuoteRejected;
        draft.ApprovalNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        draft.ReviewedAt = timeProvider.GetUtcNow();
        draft.ReviewedBy = auditActor.Name;
        await store.SaveDraftAsync(draft, cancellationToken);
        return new RejectedQuoteResult(draft.Folio, draft.Status.ToString(), draft.ApprovalNotes ?? string.Empty, false);
    }

    public async Task<AcceptedQuoteResult> AcceptApprovedQuoteAsync(string folio, string confirmationCode, CancellationToken cancellationToken)
    {
        var tenantId = RequireRole(ApiKeyRole.TenantAgent);
        if (string.IsNullOrWhiteSpace(confirmationCode))
            throw new ArgumentException("El código de confirmación es obligatorio.");

        var normalizedFolio = NormalizeFolio(folio);
        if (await store.FindEventRequestByFolioAsync(tenantId, normalizedFolio, cancellationToken) is not null)
            return new AcceptedQuoteResult(normalizedFolio, EventRequestStatus.PendingCalendarConfirmation.ToString(), true,
                "La cotización ya había sido aceptada; el apartado sigue pendiente de confirmación final de la comitiva.");

        var draft = await FindDraftAsync(tenantId, normalizedFolio, cancellationToken);
        if (!string.Equals(draft.ConfirmationCode, confirmationCode.Trim(), StringComparison.Ordinal))
            throw new ArgumentException("El código de confirmación no coincide con el folio.");
        if (draft.Status != BookingDraftStatus.QuoteApproved)
            throw new ArgumentException($"La cotización '{normalizedFolio}' no está aprobada o aún no ha sido revisada por la comitiva.");

        var now = timeProvider.GetUtcNow();
        if (draft.ExpiresAt <= now)
        {
            draft.Status = BookingDraftStatus.Expired;
            await store.SaveDraftAsync(draft, cancellationToken);
            throw new ArgumentException("La cotización expiró. Solicita una nueva revisión a la comitiva.");
        }

        draft.Status = BookingDraftStatus.ClientAccepted;
        var request = new EventRequest
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Folio = draft.Folio,
            EventTypeName = draft.EventTypeName,
            EventDate = draft.EventDate,
            EventStartAt = draft.EventStartAt,
            EventEndAt = draft.EventEndAt,
            ZoneCode = draft.ZoneCode,
            City = draft.City,
            VenueName = draft.VenueName,
            VenueAddress = draft.VenueAddress,
            Latitude = draft.Latitude,
            Longitude = draft.Longitude,
            AttendanceEstimate = draft.AttendanceEstimate,
            RequesterName = draft.RequesterName,
            RequesterContact = draft.RequesterContact,
            EstimatedTotalMxn = draft.ApprovedTotalMxn ?? draft.EstimatedTotalMxn,
            Status = EventRequestStatus.PendingCalendarConfirmation,
            ConfirmedAt = now
        };
        await store.AcceptQuoteAsync(draft, request, cancellationToken);
        return new AcceptedQuoteResult(draft.Folio, request.Status.ToString(), false,
            "Aceptación registrada. El apartado queda pendiente de confirmación final de la comitiva.");
    }

    public async Task<BookingStatusResult> GetBookingStatusAsync(string folio, CancellationToken cancellationToken)
    {
        var tenantId = RequireRole(ApiKeyRole.TenantAgent, ApiKeyRole.TenantAdmin);
        var tenantSettings = await store.GetTenantOperationalSettingsAsync(tenantId, cancellationToken);
        var timeZone = ResolveTimeZone(tenantSettings?.TimeZone);
        var normalizedFolio = NormalizeFolio(folio);
        var draft = await FindDraftAsync(tenantId, normalizedFolio, cancellationToken);
        var request = await store.FindEventRequestByFolioAsync(tenantId, normalizedFolio, cancellationToken);

        var quoteVisible = draft.Status is BookingDraftStatus.QuoteApproved or BookingDraftStatus.ClientAccepted;
        var (status, text) = DescribeStatus(draft, request);
        return new BookingStatusResult(
            draft.Folio,
            draft.EventTypeName,
            FormatDate(draft.EventDate),
            FormatTime(draft.EventStartAt, timeZone),
            FormatTime(draft.EventEndAt, timeZone),
            draft.City,
            status,
            text,
            quoteVisible,
            quoteVisible && draft.ApprovedTotalMxn is not null,
            quoteVisible ? draft.ApprovedTotalMxn ?? 0m : 0m,
            Currency,
            request?.CalendarEventLink ?? string.Empty);
    }

    public async Task<PendingCalendarListResult> GetPendingCalendarConfirmationsAsync(CancellationToken cancellationToken)
    {
        var tenantId = RequireRole(ApiKeyRole.TenantAdmin);
        var tenantSettings = await store.GetTenantOperationalSettingsAsync(tenantId, cancellationToken);
        var timeZone = ResolveTimeZone(tenantSettings?.TimeZone);
        var requests = await store.GetEventRequestsByStatusAsync(tenantId, EventRequestStatus.PendingCalendarConfirmation, cancellationToken);
        return new PendingCalendarListResult(requests.Select(x => new PendingCalendarItem(
            x.Folio,
            x.EventTypeName,
            FormatDate(x.EventDate),
            FormatTime(x.EventStartAt, timeZone),
            FormatTime(x.EventEndAt, timeZone),
            x.City,
            x.VenueName ?? string.Empty,
            x.VenueAddress ?? string.Empty,
            x.RequesterName,
            x.RequesterContact,
            x.EstimatedTotalMxn,
            Currency,
            x.ConfirmedAt.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture),
            x.AttendanceEstimate is not null,
            x.AttendanceEstimate ?? 0)).ToList());
    }

    public async Task<CalendarConfirmedResult> ConfirmCalendarEventAsync(string folio, CancellationToken cancellationToken)
    {
        var tenantId = RequireRole(ApiKeyRole.TenantAdmin);
        var normalizedFolio = NormalizeFolio(folio);
        var request = await store.FindEventRequestByFolioAsync(tenantId, normalizedFolio, cancellationToken)
            ?? throw new ArgumentException($"No existe un apartado aceptado con folio '{normalizedFolio}'.");

        if (request.Status == EventRequestStatus.CalendarConfirmed)
            return new CalendarConfirmedResult(request.Folio, request.Status.ToString(), request.CalendarEventLink ?? string.Empty, true);
        if (request.Status != EventRequestStatus.PendingCalendarConfirmation)
            throw new ArgumentException($"El apartado '{normalizedFolio}' no está pendiente de confirmación en Calendar (estado actual: {request.Status}).");
        if (request.EventStartAt is null || request.EventEndAt is null)
            throw new ArgumentException("El apartado no tiene horario de inicio/fin; no se puede crear el evento en Calendar.");

        var tenantSettings = await store.GetTenantOperationalSettingsAsync(tenantId, cancellationToken);
        var timeZone = ResolveTimeZone(tenantSettings?.TimeZone);
        var location = string.Join(", ", new[] { request.VenueName, request.VenueAddress, request.City }
            .Where(x => !string.IsNullOrWhiteSpace(x)));
        var description = $"Folio: {request.Folio}\nSolicitante: {request.RequesterName}\nContacto: {request.RequesterContact}\nTotal estimado: {request.EstimatedTotalMxn:0.00} {Currency}";
        if (request.AttendanceEstimate is not null)
            description += $"\nAforo estimado: {request.AttendanceEstimate} personas";
        var created = await calendarWriter.CreateEventAsync(new CalendarEventInput(
            tenantId,
            $"{request.EventTypeName} — {request.RequesterName} ({request.Folio})",
            location,
            description,
            request.EventStartAt.Value,
            request.EventEndAt.Value,
            timeZone.Id,
            request.Latitude,
            request.Longitude,
            tenantSettings?.CalendarId), cancellationToken);

        var now = timeProvider.GetUtcNow();
        request.Status = EventRequestStatus.CalendarConfirmed;
        request.CalendarEventId = created.EventId;
        request.CalendarEventLink = created.HtmlLink;
        request.CalendarConfirmedAt = now;

        var operation = new Operation
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Type = OperationType.Booking,
            Status = OperationStatus.Completed,
            Total = request.EstimatedTotalMxn,
            Currency = Currency,
            OccurredAt = now,
            IsSynthetic = false
        };
        await store.ConfirmCalendarAsync(request, operation, cancellationToken);
        return new CalendarConfirmedResult(request.Folio, request.Status.ToString(), request.CalendarEventLink ?? string.Empty, false);
    }

    public async Task<CalendarRejectedResult> RejectCalendarEventAsync(string folio, string? notes, CancellationToken cancellationToken)
    {
        var tenantId = RequireRole(ApiKeyRole.TenantAdmin);
        var normalizedFolio = NormalizeFolio(folio);
        var request = await store.FindEventRequestByFolioAsync(tenantId, normalizedFolio, cancellationToken)
            ?? throw new ArgumentException($"No existe un apartado aceptado con folio '{normalizedFolio}'.");

        if (request.Status == EventRequestStatus.CalendarRejected)
            return new CalendarRejectedResult(request.Folio, request.Status.ToString(), request.DecisionNotes ?? string.Empty, true);
        if (request.Status != EventRequestStatus.PendingCalendarConfirmation)
            throw new ArgumentException($"El apartado '{normalizedFolio}' no está pendiente de confirmación en Calendar (estado actual: {request.Status}).");

        request.Status = EventRequestStatus.CalendarRejected;
        request.DecisionNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        await store.SaveEventRequestAsync(request, cancellationToken);
        return new CalendarRejectedResult(request.Folio, request.Status.ToString(), request.DecisionNotes ?? string.Empty, false);
    }

    private Guid RequireRole(params ApiKeyRole[] roles)
    {
        var identity = identityAccessor.Current
            ?? throw new UnauthorizedAccessException("Authenticated role required.");
        if (!roles.Contains(identity.Role) || identity.TenantId is null)
            throw new UnauthorizedAccessException($"Required role: {string.Join(" or ", roles)}.");
        return identity.TenantId.Value;
    }

    private async Task<BookingDraft> FindDraftAsync(Guid tenantId, string folio, CancellationToken cancellationToken) =>
        await store.FindDraftByFolioAsync(tenantId, NormalizeFolio(folio), cancellationToken)
        ?? throw new ArgumentException($"No existe una solicitud con folio '{NormalizeFolio(folio)}'.");

    private (DateTimeOffset StartAt, DateTimeOffset EndAt) ParseWindow(string date, string startTime, string endTime, TimeZoneInfo timeZone)
    {
        var eventDate = ParseDate(date);
        var start = ParseTime(startTime, nameof(startTime));
        var end = ParseTime(endTime, nameof(endTime));
        var startAt = new DateTimeOffset(eventDate.ToDateTime(start), timeZone.GetUtcOffset(eventDate.ToDateTime(start)));
        var endAt = new DateTimeOffset(eventDate.ToDateTime(end), timeZone.GetUtcOffset(eventDate.ToDateTime(end)));
        if (endAt <= startAt)
            throw new ArgumentException("La hora de fin debe ser posterior a la hora de inicio.");
        return (startAt.ToUniversalTime(), endAt.ToUniversalTime());
    }

    private TimeZoneInfo ResolveTimeZone(string? tenantTimeZone) =>
        string.IsNullOrWhiteSpace(tenantTimeZone)
            ? _timeZone
            : TimeZoneInfo.FindSystemTimeZoneById(tenantTimeZone);

    private static DateOnly ParseDate(string value)
    {
        if (DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return date;
        throw new ArgumentException("La fecha debe usar formato yyyy-MM-dd.");
    }

    private static TimeOnly ParseTime(string value, string paramName)
    {
        if (TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            return time;
        throw new ArgumentException("La hora debe usar formato HH:mm (24 h).", paramName);
    }

    private static void RequireText(string value, string message)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException(message);
    }

    private static string NormalizeFolio(string folio)
    {
        if (string.IsNullOrWhiteSpace(folio))
            throw new ArgumentException("El folio es obligatorio.");
        return folio.Trim().ToUpperInvariant();
    }

    private static string NewFolio(DateOnly eventDate)
    {
        var suffix = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        return $"BK-{eventDate:yyyyMMdd}-{suffix}";
    }

    private static string NewCode() => Random.Shared.Next(1000, 10000).ToString(CultureInfo.InvariantCulture);

    private static string FormatDate(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string FormatTime(DateTimeOffset? value, TimeZoneInfo timeZone) =>
        value is null ? string.Empty : TimeZoneInfo.ConvertTime(value.Value, timeZone).ToString("HH:mm", CultureInfo.InvariantCulture);

    private PendingQuoteItem ToPendingQuoteItem(BookingDraft x, TimeZoneInfo timeZone) => new(
        x.Folio,
        x.EventTypeName,
        FormatDate(x.EventDate),
        FormatTime(x.EventStartAt, timeZone),
        FormatTime(x.EventEndAt, timeZone),
        x.City,
        x.ZoneName,
        x.VenueName ?? string.Empty,
        x.VenueAddress ?? string.Empty,
        x.RequesterName,
        x.RequesterContact,
        x.BasePriceMxn,
        x.SurchargePercent,
        x.SurchargeAmountMxn,
        x.EstimatedTotalMxn,
        Currency,
        x.CreatedAt.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture),
        x.AttendanceEstimate is not null,
        x.AttendanceEstimate ?? 0);

    private ApprovedQuoteResult ToApproved(BookingDraft draft, bool alreadyReviewed, TimeZoneInfo timeZone) => new(
        draft.Folio,
        draft.ConfirmationCode,
        draft.EventTypeName,
        FormatDate(draft.EventDate),
        FormatTime(draft.EventStartAt, timeZone),
        FormatTime(draft.EventEndAt, timeZone),
        draft.City,
        draft.VenueName ?? string.Empty,
        draft.ApprovedTotalMxn ?? draft.EstimatedTotalMxn,
        Currency,
        draft.ExpiresAt.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture),
        bookingOptions.DraftTtlMinutes,
        alreadyReviewed,
        draft.Status.ToString());

    private static (string Status, string Text) DescribeStatus(BookingDraft draft, EventRequest? request)
    {
        if (request is not null)
        {
            return request.Status switch
            {
                EventRequestStatus.PendingCalendarConfirmation => (request.Status.ToString(), "Aceptada por el cliente; pendiente de confirmación final de la comitiva."),
                EventRequestStatus.CalendarConfirmed => (request.Status.ToString(), "Apartado confirmado y evento creado en Calendar."),
                EventRequestStatus.CalendarRejected => (request.Status.ToString(), "La comitiva no confirmó el apartado en Calendar."),
                _ => (request.Status.ToString(), "Apartado en gestión.")
            };
        }
        return draft.Status switch
        {
            BookingDraftStatus.PendingOwnerReview => (draft.Status.ToString(), "Solicitud en revisión por la comitiva."),
            BookingDraftStatus.QuoteApproved => (draft.Status.ToString(), "Cotización aprobada; pendiente de aceptación del cliente."),
            BookingDraftStatus.QuoteRejected => (draft.Status.ToString(), "La comitiva no aprobó la cotización."),
            BookingDraftStatus.Expired => (draft.Status.ToString(), "La cotización expiró."),
            _ => (draft.Status.ToString(), "Solicitud registrada.")
        };
    }
}
