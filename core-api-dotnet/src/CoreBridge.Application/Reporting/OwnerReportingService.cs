using System.Globalization;
using CoreBridge.Application.Authentication;
using CoreBridge.Domain.Enums;

namespace CoreBridge.Application.Reporting;

public sealed class OwnerReportingService(
    IOwnerReportingQueries queries,
    IPermissionAuthorizer permissionAuthorizer,
    TimeProvider timeProvider,
    ReportingOptions options) : IOwnerReportingService
{
    private readonly TimeZoneInfo _timeZone = TimeZoneInfo.FindSystemTimeZoneById(options.TimeZone);

    public async Task<DailyOrdersReport> GetDailyOrdersAsync(string? date, CancellationToken cancellationToken)
    {
        await permissionAuthorizer.RequirePlatformPermissionAsync("platform.reporting.orders.read", cancellationToken);
        var localNow = TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), _timeZone);
        var selected = ParseDate(date) ?? DateOnly.FromDateTime(localNow.DateTime);
        var (startUtc, endUtc) = GetUtcRange(selected, selected.AddDays(1));
        var tenants = await queries.GetDailyOrdersAsync(startUtc, endUtc, cancellationToken);
        return new DailyOrdersReport(selected, _timeZone.Id, tenants.All(x => x.IsSynthetic), tenants);
    }

    public async Task<UsageReport> GetUsageAsync(string? month, CancellationToken cancellationToken)
    {
        await permissionAuthorizer.RequirePlatformPermissionAsync("platform.reporting.usage.read", cancellationToken);
        var localNow = TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), _timeZone);
        var selected = ParseMonth(month) ?? new DateOnly(localNow.Year, localNow.Month, 1);
        var (startUtc, endUtc) = GetUtcRange(selected, selected.AddMonths(1));
        var tenants = await queries.GetUsageAsync(startUtc, endUtc, cancellationToken);
        return new UsageReport(selected.ToString("yyyy-MM", CultureInfo.InvariantCulture), _timeZone.Id, tenants.All(x => x.IsSynthetic), tenants);
    }

    private static DateOnly? ParseDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return date;
        throw new ArgumentException("Date must use yyyy-MM-dd format.", nameof(value));
    }

    private static DateOnly? ParseMonth(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (DateOnly.TryParseExact($"{value}-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var month))
            return month;
        throw new ArgumentException("Month must use yyyy-MM format.", nameof(value));
    }

    private (DateTimeOffset StartUtc, DateTimeOffset EndUtc) GetUtcRange(DateOnly start, DateOnly end)
    {
        var startLocal = DateTime.SpecifyKind(start.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified);
        var endLocal = DateTime.SpecifyKind(end.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified);
        return (
            new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(startLocal, _timeZone)),
            new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(endLocal, _timeZone)));
    }
}
