using CoreBridge.Application.Reporting;

namespace CoreBridge.Application.Operations;

public sealed record BookingFunnelResult(
    string StartDate,
    string EndDate,
    string TimeZone,
    IReadOnlyList<TenantBookingFunnelItem> Tenants);

public sealed record TenantBookingFunnelItem(
    string TenantCode,
    string TenantName,
    string TenantStatus,
    int RequestsCreatedInPeriod,
    int RequestReceived,
    int QuotePendingReview,
    int QuoteApproved,
    int QuoteRejected,
    int ClientAccepted,
    int CalendarPendingConfirmation,
    int CalendarConfirmed,
    int CalendarRejected,
    int Expired,
    int Unknown,
    int OldestPendingAgeHours,
    IReadOnlyList<CurrencyTotal> ApprovedTotals,
    IReadOnlyList<PendingBookingItem> PendingItems);

public sealed record PendingBookingItem(
    string Folio,
    string TenantCode,
    string TenantName,
    string Stage,
    string EventTypeName,
    string EventDate,
    string StartTime,
    string EndTime,
    string City,
    int AgeHours,
    decimal EstimatedTotalMxn,
    bool HasApprovedTotal,
    decimal ApprovedTotalMxn);

public sealed record BookingTraceResult(
    bool Found,
    string Folio,
    string TenantCode,
    string TenantName,
    string Stage,
    string InternalStatus,
    string EventTypeName,
    string EventDate,
    string StartTime,
    string EndTime,
    string City,
    string CreatedAt,
    string ReviewedAt,
    string CalendarConfirmedAt,
    bool HasCalendarEventLink,
    string CalendarEventLink);

public sealed record TenantInventoryResult(IReadOnlyList<TenantInventoryItem> Tenants);

public sealed record TenantInventoryItem(
    string TenantCode,
    string TenantName,
    string Status,
    decimal MonthlyQuotaAmount,
    string MonthlyQuotaCurrency,
    string TimeZone,
    bool HasCalendarConfigured,
    int ActiveServices,
    int ActiveZones,
    int ActiveMusicians,
    string LastUsageAt,
    IReadOnlyList<TenantApiKeyInventoryItem> ApiKeys,
    IReadOnlyList<string> ConfigurationIssues);

public sealed record TenantApiKeyInventoryItem(
    string Prefix,
    string Audience,
    string RoleCode,
    bool IsUsable);

public interface IOwnerOperationsService
{
    Task<BookingFunnelResult> GetBookingFunnelAsync(string? startDate, string? endDate, string? tenantCode, bool includePendingItems, CancellationToken cancellationToken);
    Task<BookingTraceResult> FindBookingAsync(string folio, CancellationToken cancellationToken);
    Task<TenantInventoryResult> GetTenantInventoryAsync(string? tenantCode, CancellationToken cancellationToken);
}
