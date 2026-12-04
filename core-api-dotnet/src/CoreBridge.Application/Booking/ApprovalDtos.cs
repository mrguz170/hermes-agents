namespace CoreBridge.Application.Booking;

public sealed record SubmitBookingRequestInput(
    string EventType,
    string EventDate,
    string StartTime,
    string EndTime,
    string Zone,
    string City,
    string VenueName,
    string VenueAddress,
    string RequesterName,
    string RequesterContact,
    decimal? Latitude = null,
    decimal? Longitude = null,
    int? AttendanceEstimate = null);

public sealed record SubmittedBookingRequest(
    string Folio,
    string EventTypeName,
    string EventDate,
    string StartTime,
    string EndTime,
    string City,
    string VenueName,
    string Status,
    string Message);

public sealed record PendingQuoteItem(
    string Folio,
    string EventTypeName,
    string EventDate,
    string StartTime,
    string EndTime,
    string City,
    string ZoneName,
    string VenueName,
    string VenueAddress,
    string RequesterName,
    string RequesterContact,
    decimal BasePriceMxn,
    decimal SurchargePercent,
    decimal SurchargeAmountMxn,
    decimal EstimatedTotalMxn,
    string Currency,
    string CreatedAt,
    bool HasAttendanceEstimate,
    int AttendanceEstimate);

public sealed record PendingQuoteListResult(IReadOnlyList<PendingQuoteItem> Requests);

public sealed record ApprovedQuoteResult(
    string Folio,
    string ConfirmationCode,
    string EventTypeName,
    string EventDate,
    string StartTime,
    string EndTime,
    string City,
    string VenueName,
    decimal ApprovedTotalMxn,
    string Currency,
    string ExpiresAt,
    int ExpiresInMinutes,
    bool AlreadyReviewed,
    string Status);

public sealed record RejectedQuoteResult(
    string Folio,
    string Status,
    string Notes,
    bool AlreadyReviewed);

public sealed record AcceptedQuoteResult(
    string Folio,
    string Status,
    bool AlreadyAccepted,
    string Message);

public sealed record BookingStatusResult(
    string Folio,
    string EventTypeName,
    string EventDate,
    string StartTime,
    string EndTime,
    string City,
    string Status,
    string StatusText,
    bool QuoteVisible,
    bool HasApprovedTotal,
    decimal ApprovedTotalMxn,
    string Currency,
    string CalendarEventLink);

public sealed record PendingCalendarItem(
    string Folio,
    string EventTypeName,
    string EventDate,
    string StartTime,
    string EndTime,
    string City,
    string VenueName,
    string VenueAddress,
    string RequesterName,
    string RequesterContact,
    decimal EstimatedTotalMxn,
    string Currency,
    string AcceptedAt,
    bool HasAttendanceEstimate,
    int AttendanceEstimate);

public sealed record PendingCalendarListResult(IReadOnlyList<PendingCalendarItem> Requests);

public sealed record CalendarConfirmedResult(
    string Folio,
    string Status,
    string CalendarEventLink,
    bool AlreadyConfirmed);

public sealed record CalendarRejectedResult(
    string Folio,
    string Status,
    string Notes,
    bool AlreadyReviewed);
