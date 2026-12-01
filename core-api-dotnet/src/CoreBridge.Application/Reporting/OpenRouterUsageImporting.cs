using CoreBridge.Domain;

namespace CoreBridge.Application.Reporting;

public sealed class OpenRouterUsageOptions
{
    public bool Enabled { get; set; } = true;
    public string ManagementKey { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://openrouter.ai";
    public int PollIntervalMinutes { get; set; } = 30;
    public string? ApiKeyHash { get; set; }
    public Guid AttributionTenantId { get; set; } = PlatformIds.PlatformTenantId;
}

public sealed record OpenRouterActivityItem(
    DateOnly Date,
    string Model,
    string ModelPermaslug,
    string EndpointId,
    string ProviderName,
    long PromptTokens,
    long CompletionTokens,
    long ReasoningTokens,
    long CachedTokens,
    long Requests,
    decimal Usage,
    decimal ByokUsageInference);

public sealed record OpenRouterUsageImportResult(int Fetched, int Inserted, int Updated, int Unchanged);

public interface IOpenRouterActivitySource
{
    Task<IReadOnlyList<OpenRouterActivityItem>> GetActivityAsync(CancellationToken cancellationToken);
}

public interface IOpenRouterUsageImporter
{
    Task<OpenRouterUsageImportResult> ImportAsync(CancellationToken cancellationToken);
}
