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
            .Select(x => new
            {
                x.TenantId,
                Currency = x.CostCurrency,
                Input = x.InputTokens,
                Output = x.OutputTokens,
                Cost = x.CostAmount,
                x.IsSynthetic
            })
            .ToListAsync(cancellationToken);

        return tenants.Select(tenant =>
        {
            var rows = usage.Where(x => x.TenantId == tenant.Id && x.Currency == tenant.MonthlyQuotaCurrency).ToList();
            var cost = rows.Sum(x => x.Cost);
            var percent = tenant.MonthlyQuotaAmount > 0m
                ? Math.Round(cost / tenant.MonthlyQuotaAmount * 100m, 2, MidpointRounding.AwayFromZero)
                : 0m;
            return new TenantUsageReportItem(
                tenant.Id,
                tenant.Name,
                rows.Sum(x => x.Input),
                rows.Sum(x => x.Output),
                cost,
                tenant.MonthlyQuotaAmount,
                tenant.MonthlyQuotaCurrency,
                percent,
                rows.All(x => x.IsSynthetic));
        }).ToList();
    }
}
