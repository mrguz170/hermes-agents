namespace CoreBridge.Application.Booking;

public sealed record TenantBranding(string Name, string? AccentColor, byte[]? Logo);

public sealed record QuotePdfModel(
    string TenantName,
    string Folio,
    string ClientName,
    string EventTypeName,
    string EventDate,
    string StartTime,
    string EndTime,
    string VenueName,
    string VenueAddress,
    string City,
    decimal BasePriceMxn,
    string ZoneName,
    decimal SurchargeAmountMxn,
    decimal TotalMxn,
    string Currency,
    string ValidUntil,
    string IssuedAt,
    string? AccentColor = null,
    byte[]? LogoBytes = null,
    int? AttendanceEstimate = null);

public interface IQuotePdfRenderer
{
    byte[] Render(QuotePdfModel model);
}

public interface IQuotePdfService
{
    /// <summary>Genera el PDF de una cotización aprobada. Falla si el folio no existe o la cotización aún no es visible para el cliente.</summary>
    Task<byte[]> GenerateQuotePdfAsync(string folio, CancellationToken cancellationToken);
}
