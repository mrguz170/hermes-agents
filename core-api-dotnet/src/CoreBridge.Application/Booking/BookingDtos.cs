namespace CoreBridge.Application.Booking;

public sealed record ServiceCatalogItem(
    string Code,
    string Name,
    string Description,
    string IncludesText,
    decimal BasePriceMxn,
    int DurationMinutes);

public sealed record ServiceCatalogResult(
    string Currency,
    IReadOnlyList<ServiceCatalogItem> Services);

public sealed record AvailabilityResult(
    string Date,
    bool Available,
    string? Reason);

public sealed record MusicianItem(
    string Name,
    string Role,
    string? Phone,
    bool IsAuthorizedContact);

public sealed record MusicianListResult(
    IReadOnlyList<MusicianItem> Members);

public sealed record PreparedBooking(
    string Folio,
    string ConfirmationCode,
    string EventTypeName,
    string EventDate,
    string City,
    string ZoneName,
    decimal BasePriceMxn,
    decimal SurchargePercent,
    decimal SurchargeAmountMxn,
    decimal EstimatedTotalMxn,
    string Currency,
    string ExpiresAt,
    int ExpiresInMinutes,
    string Disclaimer);

public sealed record ConfirmedBooking(
    string Folio,
    string EventTypeName,
    string EventDate,
    string City,
    decimal EstimatedTotalMxn,
    string Currency,
    string Status,
    string ConfirmedAt,
    bool AlreadyConfirmed,
    string Disclaimer);
