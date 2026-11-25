namespace CoreBridge.Application.Reporting;

public interface IOwnerReportingQueries
{
    Task<IReadOnlyList<TenantOrdersReportItem>> GetDailyOrdersAsync(
        DateTimeOffset startUtc,
        DateTimeOffset endUtc,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<TenantUsageReportItem>> GetUsageAsync(
        DateTimeOffset startUtc,
        DateTimeOffset endUtc,
        CancellationToken cancellationToken);
}

public interface IOwnerReportingService
{
    Task<DailyOrdersReport> GetDailyOrdersAsync(string? date, CancellationToken cancellationToken);
    Task<UsageReport> GetUsageAsync(string? month, CancellationToken cancellationToken);
}
