using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CoreBridge.Application.Reporting;
using CoreBridge.Domain.Entities;
using CoreBridge.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CoreBridge.Infrastructure.Reporting;

public sealed class OpenRouterUsageImporter(
    CoreBridgeDbContext dbContext,
    IOpenRouterActivitySource activitySource,
    OpenRouterUsageOptions options) : IOpenRouterUsageImporter
{
    private const string Source = "openrouter";

    public async Task<OpenRouterUsageImportResult> ImportAsync(CancellationToken cancellationToken)
    {
        var rows = await activitySource.GetActivityAsync(cancellationToken);
        var windows = rows
            .GroupBy(x => new { x.Date, x.Model, x.ModelPermaslug, x.EndpointId, x.ProviderName })
            .Select(group => new OpenRouterActivityItem(
                group.Key.Date,
                group.Key.Model,
                group.Key.ModelPermaslug,
                group.Key.EndpointId,
                group.Key.ProviderName,
                group.Sum(x => x.PromptTokens),
                group.Sum(x => x.CompletionTokens),
                group.Sum(x => x.ReasoningTokens),
                group.Sum(x => x.CachedTokens),
                group.Sum(x => x.Requests),
                group.Sum(x => x.Usage),
                group.Sum(x => x.ByokUsageInference)))
            .ToList();
        if (windows.Count == 0)
            return new OpenRouterUsageImportResult(0, 0, 0, 0);

        var tenantId = options.AttributionTenantId;
        var minOccurredAt = windows.Min(x => ToOccurredAt(x.Date));
        var maxOccurredAt = windows.Max(x => ToOccurredAt(x.Date));
        var existingRows = await dbContext.UsageLogs
            .Where(x => x.TenantId == tenantId && x.Source == Source && x.OccurredAt >= minOccurredAt && x.OccurredAt <= maxOccurredAt)
            .ToListAsync(cancellationToken);
        var existingByKey = existingRows
            .Where(x => !string.IsNullOrWhiteSpace(x.ExternalKey))
            .GroupBy(x => x.ExternalKey!)
            .ToDictionary(x => x.Key, x => x.First());

        var inserted = 0;
        var updated = 0;
        var unchanged = 0;
        foreach (var window in windows)
        {
            var externalKey = ComputeExternalKey(window);
            var occurredAt = ToOccurredAt(window.Date);
            var inputTokens = window.PromptTokens;
            var outputTokens = window.CompletionTokens;
            var cost = decimal.Round(window.Usage, 6, MidpointRounding.AwayFromZero);
            var model = Truncate(window.Model, 200);

            if (!existingByKey.TryGetValue(externalKey, out var existing))
            {
                dbContext.UsageLogs.Add(new UsageLog
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    Source = Source,
                    ExternalKey = externalKey,
                    Model = model,
                    InputTokens = inputTokens,
                    OutputTokens = outputTokens,
                    CostAmount = cost,
                    CostCurrency = "USD",
                    OccurredAt = occurredAt,
                    IsSynthetic = false
                });
                inserted++;
                continue;
            }

            if (existing.Model != model || existing.InputTokens != inputTokens || existing.OutputTokens != outputTokens ||
                existing.CostAmount != cost || existing.CostCurrency != "USD" || existing.OccurredAt != occurredAt || existing.IsSynthetic)
            {
                existing.Model = model;
                existing.InputTokens = inputTokens;
                existing.OutputTokens = outputTokens;
                existing.CostAmount = cost;
                existing.CostCurrency = "USD";
                existing.OccurredAt = occurredAt;
                existing.IsSynthetic = false;
                updated++;
            }
            else
            {
                unchanged++;
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return new OpenRouterUsageImportResult(windows.Count, inserted, updated, unchanged);
    }

    internal static string ComputeExternalKey(OpenRouterActivityItem item)
    {
        var payload = string.Join('\u001f',
            item.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            item.Model.Trim(),
            item.ModelPermaslug.Trim(),
            item.EndpointId.Trim(),
            item.ProviderName.Trim());
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
    }

    private static DateTimeOffset ToOccurredAt(DateOnly date) =>
        new(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
