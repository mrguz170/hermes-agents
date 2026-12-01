namespace CoreBridge.Application.Reporting;

public sealed record CurrencyTotal(
    string Currency,
    decimal Amount);

public sealed record TenantOrdersReportItem(
    Guid TenantId,
    string TenantName,
    int OperationCount,
    bool IsSynthetic,
    IReadOnlyList<CurrencyTotal> Totals);

public sealed record DailyOrdersReport(
    DateOnly Date,
    string TimeZone,
    bool IsSynthetic,
    IReadOnlyList<TenantOrdersReportItem> Tenants);

public sealed record TenantUsageReportItem(
    Guid TenantId,
    string TenantName,
    long InputTokens,
    long OutputTokens,
    decimal CostAmount,
    decimal QuotaAmount,
    string Currency,
    decimal UsagePercent,
    bool IsSynthetic);

public sealed record UsageReport(
    string Month,
    string TimeZone,
    bool IsSynthetic,
    IReadOnlyList<TenantUsageReportItem> Tenants);
