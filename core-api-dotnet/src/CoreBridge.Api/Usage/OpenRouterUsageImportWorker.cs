using CoreBridge.Application.Reporting;

namespace CoreBridge.Api.Usage;

public sealed class OpenRouterUsageImportWorker(
    IServiceScopeFactory scopeFactory,
    OpenRouterUsageOptions options,
    ILogger<OpenRouterUsageImportWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Enabled)
        {
            logger.LogInformation("OpenRouter usage importer is disabled.");
            return;
        }
        if (string.IsNullOrWhiteSpace(options.ManagementKey))
        {
            logger.LogInformation("OpenRouter usage importer is idle: OpenRouterUsage:ManagementKey is not configured.");
            return;
        }

        var interval = TimeSpan.FromMinutes(Math.Max(1, options.PollIntervalMinutes));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var importer = scope.ServiceProvider.GetRequiredService<IOpenRouterUsageImporter>();
                var result = await importer.ImportAsync(stoppingToken);
                logger.LogInformation(
                    "OpenRouter usage import completed: fetched {Fetched}, inserted {Inserted}, updated {Updated}, unchanged {Unchanged}.",
                    result.Fetched, result.Inserted, result.Updated, result.Unchanged);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "OpenRouter usage import failed; will retry on the next interval.");
            }

            try
            {
                await Task.Delay(interval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
