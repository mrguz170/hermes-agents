using System.Globalization;
using CoreBridge.Application.Authentication;
using CoreBridge.Application.Operations;
using CoreBridge.Application.Reporting;
using CoreBridge.Domain.Entities;
using CoreBridge.Domain.Enums;
using CoreBridge.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CoreBridge.Infrastructure.Operations;

public sealed class OwnerOperationsService(
    CoreBridgeDbContext dbContext,
    IPermissionAuthorizer permissionAuthorizer,
    TimeProvider timeProvider,
    ReportingOptions reportingOptions) : IOwnerOperationsService
{
    private readonly TimeZoneInfo _defaultTimeZone = TimeZoneInfo.FindSystemTimeZoneById(reportingOptions.TimeZone);

    public async Task<BookingFunnelResult> GetBookingFunnelAsync(string? startDate, string? endDate, string? tenantCode, bool includePendingItems, CancellationToken cancellationToken)
    {
        await permissionAuthorizer.RequirePlatformPermissionAsync("platform.booking_funnel.read", cancellationToken);
        var localNow = TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), _defaultTimeZone);
        var end = ParseDate(endDate) ?? DateOnly.FromDateTime(localNow.DateTime);
        var start = ParseDate(startDate) ?? end.AddDays(-30);
        if (start > end)
            throw new ArgumentException("startDate no puede ser posterior a endDate.");
        var tenants = await GetTenantsAsync(tenantCode, cancellationToken);
        var cases = await LoadCasesAsync(tenants, cancellationToken);
        var now = timeProvider.GetUtcNow();

        var items = tenants.Select(tenant =>
        {
            var tenantCases = cases.Where(x => x.TenantId == tenant.Id).ToList();
            var counts = tenantCases.GroupBy(x => x.Stage).ToDictionary(x => x.Key, x => x.Count());
            var pending = tenantCases.Where(x => IsPendingStage(x.Stage))
                .OrderBy(x => x.CreatedAt)
                .ToList();
            var approvedTotal = tenantCases.Sum(x => x.HasApprovedTotal ? x.ApprovedTotalMxn : 0m);
            var pendingItems = includePendingItems
                ? pending.Take(20).Select(x => ToPendingItem(x, tenant, now)).ToList()
                : [];
            return new TenantBookingFunnelItem(
                TenantCode(tenant), tenant.Name, tenant.Status.ToString(),
                tenantCases.Count(x => x.CreatedAt >= StartOfDayUtc(start) && x.CreatedAt < StartOfDayUtc(end.AddDays(1))),
                Count(counts, "request_received"), Count(counts, "quote_pending_review"), Count(counts, "quote_approved"),
                Count(counts, "quote_rejected"), Count(counts, "client_accepted"), Count(counts, "calendar_pending_confirmation"),
                Count(counts, "calendar_confirmed"), Count(counts, "calendar_rejected"), Count(counts, "expired"), Count(counts, "unknown"),
                pending.Count == 0 ? 0 : AgeHours(pending[0].CreatedAt, now),
                approvedTotal == 0m ? [] : [new CurrencyTotal("MXN", approvedTotal)],
                pendingItems);
        }).ToList();
        return new BookingFunnelResult(start.ToString("yyyy-MM-dd"), end.ToString("yyyy-MM-dd"), _defaultTimeZone.Id, items);
    }

    public async Task<BookingTraceResult> FindBookingAsync(string folio, CancellationToken cancellationToken)
    {
        await permissionAuthorizer.RequirePlatformPermissionAsync("platform.booking_trace.read", cancellationToken);
        if (string.IsNullOrWhiteSpace(folio))
            throw new ArgumentException("folio es obligatorio.");
        var normalized = folio.Trim().ToUpperInvariant();
        var tenants = await dbContext.Tenants.AsNoTracking().ToListAsync(cancellationToken);
        var cases = await LoadCasesAsync(tenants, cancellationToken);
        var found = cases.SingleOrDefault(x => x.Folio == normalized);
        if (found is null)
            return new BookingTraceResult(false, normalized, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, false, string.Empty);
        var tenant = tenants.Single(x => x.Id == found.TenantId);
        var zone = ResolveTimeZone(tenant.TimeZone);
        return new BookingTraceResult(
            true, found.Folio, TenantCode(tenant), tenant.Name, found.Stage, found.InternalStatus, found.EventTypeName,
            found.EventDate.ToString("yyyy-MM-dd"), FormatTime(found.EventStartAt, zone), FormatTime(found.EventEndAt, zone), found.City,
            FormatTimestamp(found.CreatedAt), FormatNullableTimestamp(found.ReviewedAt), FormatNullableTimestamp(found.CalendarConfirmedAt),
            found.CalendarEventLink.Length > 0, found.CalendarEventLink);
    }

    public async Task<TenantInventoryResult> GetTenantInventoryAsync(string? tenantCode, CancellationToken cancellationToken)
    {
        await permissionAuthorizer.RequirePlatformPermissionAsync("platform.tenant_inventory.read", cancellationToken);
        var tenants = await GetTenantsAsync(tenantCode, cancellationToken);
        var tenantIds = tenants.Select(x => x.Id).ToHashSet();
        var keys = await dbContext.ApiKeys.AsNoTracking().Include(x => x.RoleDefinition).Where(x => x.TenantId != null && tenantIds.Contains(x.TenantId.Value)).ToListAsync(cancellationToken);
        var serviceCounts = (await dbContext.EventTypes.AsNoTracking().Where(x => tenantIds.Contains(x.TenantId)).GroupBy(x => x.TenantId).Select(x => new { x.Key, Count = x.Count() }).ToListAsync(cancellationToken)).ToDictionary(x => x.Key, x => x.Count);
        var zoneCounts = (await dbContext.ZoneSurcharges.AsNoTracking().Where(x => tenantIds.Contains(x.TenantId)).GroupBy(x => x.TenantId).Select(x => new { x.Key, Count = x.Count() }).ToListAsync(cancellationToken)).ToDictionary(x => x.Key, x => x.Count);
        var musicianCounts = (await dbContext.Musicians.AsNoTracking().Where(x => tenantIds.Contains(x.TenantId)).GroupBy(x => x.TenantId).Select(x => new { x.Key, Count = x.Count() }).ToListAsync(cancellationToken)).ToDictionary(x => x.Key, x => x.Count);
        var usage = await dbContext.UsageLogs.AsNoTracking().Where(x => tenantIds.Contains(x.TenantId)).GroupBy(x => x.TenantId).Select(x => new { x.Key, Last = x.Max(y => y.OccurredAt) }).ToListAsync(cancellationToken);
        var now = timeProvider.GetUtcNow();

        var items = tenants.Select(tenant =>
        {
            var issues = new List<string>();
            if (string.IsNullOrWhiteSpace(tenant.Code)) issues.Add("missing_tenant_code");
            if (string.IsNullOrWhiteSpace(tenant.CalendarId)) issues.Add("missing_calendar_id");
            if (string.IsNullOrWhiteSpace(tenant.TimeZone)) issues.Add("missing_timezone");
            else if (!IsValidTimeZone(tenant.TimeZone)) issues.Add("invalid_timezone");
            if (tenant.MonthlyQuotaAmount <= 0m) issues.Add("missing_or_zero_quota");
            if (!keys.Any(x => x.TenantId == tenant.Id && x.Audience == ApiKeyAudience.TenantPublic)) issues.Add("missing_public_api_key");
            if (!keys.Any(x => x.TenantId == tenant.Id && x.Audience == ApiKeyAudience.TenantInternal)) issues.Add("missing_internal_api_key");
            return new TenantInventoryItem(
                TenantCode(tenant), tenant.Name, tenant.Status.ToString(), tenant.MonthlyQuotaAmount, tenant.MonthlyQuotaCurrency,
                tenant.TimeZone ?? string.Empty, !string.IsNullOrWhiteSpace(tenant.CalendarId),
                GetCount(serviceCounts, tenant.Id), GetCount(zoneCounts, tenant.Id), GetCount(musicianCounts, tenant.Id),
                usage.Where(x => x.Key == tenant.Id).Select(x => FormatTimestamp(x.Last)).FirstOrDefault() ?? string.Empty,
                keys.Where(x => x.TenantId == tenant.Id).OrderBy(x => x.Audience).ThenBy(x => x.Prefix)
                    .Select(x => new TenantApiKeyInventoryItem(x.Prefix, x.Audience.ToString(), x.RoleDefinition?.Code ?? string.Empty,
                        x.RevokedAt is null && (x.ExpiresAt is null || x.ExpiresAt > now))).ToList(),
                issues);
        }).ToList();
        return new TenantInventoryResult(items);
    }

    private async Task<List<Tenant>> GetTenantsAsync(string? tenantCode, CancellationToken cancellationToken)
    {
        var query = dbContext.Tenants.AsNoTracking().OrderBy(x => x.Name).AsQueryable();
        if (!string.IsNullOrWhiteSpace(tenantCode))
        {
            var normalized = tenantCode.Trim().ToLowerInvariant();
            query = query.Where(x => x.Code != null && x.Code.ToLower() == normalized).OrderBy(x => x.Name);
            var tenant = await query.SingleOrDefaultAsync(cancellationToken);
            if (tenant is null)
                throw new ArgumentException($"No existe tenant con tenantCode '{normalized}'.");
            return [tenant];
        }
        return await query.ToListAsync(cancellationToken);
    }

    private async Task<List<CaseSnapshot>> LoadCasesAsync(IReadOnlyList<Tenant> tenants, CancellationToken cancellationToken)
    {
        var tenantIds = tenants.Select(x => x.Id).ToHashSet();
        var drafts = await dbContext.BookingDrafts.AsNoTracking().Where(x => tenantIds.Contains(x.TenantId)).ToListAsync(cancellationToken);
        var requests = await dbContext.EventRequests.AsNoTracking().Where(x => tenantIds.Contains(x.TenantId)).ToListAsync(cancellationToken);
        var requestByCase = requests.GroupBy(x => (x.TenantId, x.Folio)).ToDictionary(x => x.Key, x => x.OrderByDescending(y => y.CreatedAt).First());
        return drafts.Select(draft =>
        {
            requestByCase.TryGetValue((draft.TenantId, draft.Folio), out var request);
            var stage = request?.Status switch
            {
                EventRequestStatus.PendingCalendarConfirmation => "calendar_pending_confirmation",
                EventRequestStatus.CalendarConfirmed => "calendar_confirmed",
                EventRequestStatus.CalendarRejected => "calendar_rejected",
                EventRequestStatus.PendingGestion => "client_accepted",
                _ => draft.Status switch
                {
                    BookingDraftStatus.PendingOwnerReview => "quote_pending_review",
                    BookingDraftStatus.QuoteApproved => "quote_approved",
                    BookingDraftStatus.QuoteRejected => "quote_rejected",
                    BookingDraftStatus.ClientAccepted => "client_accepted",
                    BookingDraftStatus.Expired => "expired",
                    BookingDraftStatus.Pending or BookingDraftStatus.Confirmed => "request_received",
                    _ => "unknown"
                }
            };
            return new CaseSnapshot(draft.TenantId, draft.Folio, stage, request?.Status.ToString() ?? draft.Status.ToString(),
                draft.EventTypeName, draft.EventDate, draft.EventStartAt, draft.EventEndAt, draft.City, draft.CreatedAt,
                draft.ReviewedAt, request?.CalendarConfirmedAt, request?.CalendarEventLink ?? string.Empty,
                draft.EstimatedTotalMxn, draft.ApprovedTotalMxn is not null, draft.ApprovedTotalMxn ?? 0m);
        }).ToList();
    }

    private PendingBookingItem ToPendingItem(CaseSnapshot item, Tenant tenant, DateTimeOffset now)
    {
        var zone = ResolveTimeZone(tenant.TimeZone);
        return new PendingBookingItem(item.Folio, TenantCode(tenant), tenant.Name, item.Stage, item.EventTypeName,
            item.EventDate.ToString("yyyy-MM-dd"), FormatTime(item.EventStartAt, zone), FormatTime(item.EventEndAt, zone), item.City,
            AgeHours(item.CreatedAt, now), item.EstimatedTotalMxn, item.HasApprovedTotal, item.ApprovedTotalMxn);
    }

    private static int Count(IReadOnlyDictionary<string, int> counts, string stage) => counts.TryGetValue(stage, out var count) ? count : 0;
    private static int GetCount(IReadOnlyDictionary<Guid, int> counts, Guid tenantId) => counts.TryGetValue(tenantId, out var count) ? count : 0;
    private static bool IsPendingStage(string stage) => stage is "quote_pending_review" or "quote_approved" or "client_accepted" or "calendar_pending_confirmation";
    private static int AgeHours(DateTimeOffset createdAt, DateTimeOffset now) => Math.Max(0, (int)Math.Floor((now - createdAt).TotalHours));
    private static string TenantCode(Tenant tenant) => tenant.Code ?? string.Empty;
    private static DateOnly? ParseDate(string? value) => string.IsNullOrWhiteSpace(value) ? null : DateOnly.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    private DateTimeOffset StartOfDayUtc(DateOnly date) => new(TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified), _defaultTimeZone));
    private TimeZoneInfo ResolveTimeZone(string? id) => IsValidTimeZone(id) ? TimeZoneInfo.FindSystemTimeZoneById(id!) : _defaultTimeZone;
    private static bool IsValidTimeZone(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return false;
        try { TimeZoneInfo.FindSystemTimeZoneById(id); return true; } catch { return false; }
    }
    private static string FormatTime(DateTimeOffset? value, TimeZoneInfo zone) => value is null ? string.Empty : TimeZoneInfo.ConvertTime(value.Value, zone).ToString("HH:mm");
    private static string FormatTimestamp(DateTimeOffset value) => value.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);
    private static string FormatNullableTimestamp(DateTimeOffset? value) => value is null ? string.Empty : FormatTimestamp(value.Value);

    private sealed record CaseSnapshot(
        Guid TenantId, string Folio, string Stage, string InternalStatus, string EventTypeName, DateOnly EventDate,
        DateTimeOffset? EventStartAt, DateTimeOffset? EventEndAt, string City, DateTimeOffset CreatedAt,
        DateTimeOffset? ReviewedAt, DateTimeOffset? CalendarConfirmedAt, string CalendarEventLink,
        decimal EstimatedTotalMxn, bool HasApprovedTotal, decimal ApprovedTotalMxn);
}
