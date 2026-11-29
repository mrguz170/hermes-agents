using CoreBridge.Application.Authentication;
using CoreBridge.Application.Reporting;
using CoreBridge.Domain.Enums;

namespace CoreBridge.Application.Booking;

public sealed class QuotePdfService(
    IBookingStore store,
    IQuotePdfRenderer renderer,
    IRequestIdentityAccessor identityAccessor,
    TimeProvider timeProvider,
    ReportingOptions reportingOptions) : IQuotePdfService
{
    private const string Currency = "MXN";
    private readonly TimeZoneInfo _timeZone = TimeZoneInfo.FindSystemTimeZoneById(reportingOptions.TimeZone);

    public async Task<byte[]> GenerateQuotePdfAsync(string folio, CancellationToken cancellationToken)
    {
        var identity = identityAccessor.Current
            ?? throw new InvalidOperationException("Se requiere autenticación.");
        if (identity.Role is not (ApiKeyRole.TenantAgent or ApiKeyRole.TenantAdmin) || identity.TenantId is null)
            throw new InvalidOperationException("La API key no tiene permiso para generar cotizaciones.");
        var tenantId = identity.TenantId.Value;

        var normalizedFolio = folio.Trim().ToUpperInvariant();
        var draft = await store.FindDraftByFolioAsync(tenantId, normalizedFolio, cancellationToken)
            ?? throw new ArgumentException($"No existe una cotización con folio '{normalizedFolio}'.");

        var visible = draft.Status is BookingDraftStatus.QuoteApproved or BookingDraftStatus.ClientAccepted;
        if (!visible)
        {
            var request = await store.FindEventRequestByFolioAsync(tenantId, normalizedFolio, cancellationToken);
            visible = request is not null;
        }
        if (!visible)
            throw new ArgumentException("La cotización aún no está aprobada; el PDF se genera sólo después de la aprobación de la comitiva.");

        var branding = await store.GetTenantBrandingAsync(tenantId, cancellationToken);
        var tenantSettings = await store.GetTenantOperationalSettingsAsync(tenantId, cancellationToken);
        var timeZone = string.IsNullOrWhiteSpace(tenantSettings?.TimeZone)
            ? _timeZone
            : TimeZoneInfo.FindSystemTimeZoneById(tenantSettings.TimeZone);
        var now = timeProvider.GetUtcNow();
        string FormatTime(DateTimeOffset? value) =>
            value is null ? string.Empty : TimeZoneInfo.ConvertTime(value.Value, timeZone).ToString("HH:mm");
        var validUntilLocal = TimeZoneInfo.ConvertTime(draft.ExpiresAt, timeZone);

        var model = new QuotePdfModel(
            branding?.Name ?? string.Empty,
            draft.Folio,
            draft.RequesterName,
            draft.EventTypeName,
            draft.EventDate.ToString("yyyy-MM-dd"),
            FormatTime(draft.EventStartAt),
            FormatTime(draft.EventEndAt),
            draft.VenueName ?? string.Empty,
            draft.VenueAddress ?? string.Empty,
            draft.City,
            draft.BasePriceMxn,
            draft.ZoneName,
            draft.SurchargeAmountMxn,
            draft.ApprovedTotalMxn ?? draft.EstimatedTotalMxn,
            Currency,
            validUntilLocal.ToString("yyyy-MM-dd HH:mm"),
            TimeZoneInfo.ConvertTime(now, timeZone).ToString("yyyy-MM-dd HH:mm"),
            branding?.AccentColor,
            branding?.Logo,
            draft.AttendanceEstimate);

        return renderer.Render(model);
    }
}
