using CoreBridge.Application.Reporting;
using CoreBridge.Domain.Enums;
using CoreBridge.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CoreBridge.Infrastructure.Reporting;

public sealed class OwnerReportingQueries(CoreBridgeDbContext dbContext) : IOwnerReportingQueries
{
    public async Task<IReadOnlyList<TenantOrdersReportItem>> GetDailyOrdersAsync(
        DateTimeOffset startUtc,
        DateTimeOffset endUtc,
        CancellationToken cancellationToken)
    {
        var tenants = await dbContext.Tenants.AsNoTracking().OrderBy(x => x.Name).ToListAsync(cancellationToken);
        var operations = await dbContext.Operations.AsNoTracking()
            .Where(x => x.Status == OperationStatus.Completed &&
                        x.OccurredAt >= startUtc && x.OccurredAt < endUtc)
            .Select(x => new { x.TenantId, x.Currency, x.Total, x.IsSynthetic })
            .ToListAsync(cancellationToken);

        return tenants.Select(tenant =>
        {
            var ops = operations.Where(x => x.TenantId == tenant.Id).ToList();
            var totals = ops.GroupBy(x => x.Currency)
                .Select(g => new CurrencyTotal(g.Key, g.Sum(x => x.Total)))
                .OrderBy(x => x.Currency)
                .ToList();
            return new TenantOrdersReportItem(
                tenant.Id, tenant.Name, ops.Count, ops.All(x => x.IsSynthetic), totals);
        }).ToList();
    }

    public async Task<IReadOnlyList<TenantUsageReportItem>> GetUsageAsync(
        DateTimeOffset startUtc,
        DateTimeOffset endUtc,
        CancellationToken cancellationToken)
    {
        var tenants = await dbContext.Tenants.AsNoTracking().OrderBy(x => x.Name).ToListAsync(cancellationToken);
        var usage = await dbContext.UsageLogs.AsNoTracking()
            .Where(x => x.OccurredAt >= startUtc && x.OccurredAt < endUtc)
            .GroupBy(x => new { x.TenantId, x.CostCurrency })
            .Select(x => new
            {
                TenantId = x.Key.TenantId,
                Currency = x.Key.CostCurrency,
                Input = x.Sum(y => y.InputTokens),
                Output = x.Sum(y => y.OutputTokens),
                Cost = x.Sum(y => y.CostAmount)
            })
            .ToListAsync(cancellationToken);

        return tenants.Select(tenant =>
        {
            var item = usage.SingleOrDefault(x => x.TenantId == tenant.Id && x.Currency == tenant.MonthlyQuotaCurrency);
            var cost = item?.Cost ?? 0m;
            var percent = tenant.MonthlyQuotaAmount > 0m
                ? Math.Round(cost / tenant.MonthlyQuotaAmount * 100m, 2, MidpointRounding.AwayFromZero)
                : 0m;
            return new TenantUsageReportItem(
                tenant.Id,
                tenant.Name,
                item?.Input ?? 0,
                item?.Output ?? 0,
                cost,
                tenant.MonthlyQuotaAmount,
                tenant.MonthlyQuotaCurrency,
                percent);
        }).ToList();
    }
}
