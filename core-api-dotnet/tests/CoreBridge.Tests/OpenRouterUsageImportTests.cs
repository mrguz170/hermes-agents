using System.Net;
using System.Text;
using System.Text.Json;
using CoreBridge.Application.Reporting;
using CoreBridge.Domain;
using CoreBridge.Domain.Entities;
using CoreBridge.Domain.Enums;
using CoreBridge.Infrastructure.Authentication;
using CoreBridge.Infrastructure.Reporting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CoreBridge.Tests;

public sealed class OpenRouterUsageImportTests(CoreBridgeFactory factory) : IClassFixture<CoreBridgeFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task ActivitySourceParsesOpenRouterRowsAndBuildsFilteredRequest()
    {
        const string json = """
            {
              "data": [
                {
                  "date": "2026-01-10",
                  "model": "openai/gpt-4.1",
                  "model_permaslug": "openai/gpt-4.1-2025-04-14",
                  "endpoint_id": "550e8400-e29b-41d4-a716-446655440000",
                  "provider_name": "OpenAI",
                  "prompt_tokens": 50,
                  "completion_tokens": 125,
                  "reasoning_tokens": 25,
                  "cached_tokens": 10,
                  "requests": 5,
                  "usage": 0.015,
                  "byok_usage_inference": 0.012
                },
                {
                  "date": "2026-01-11T00:00:00+00:00",
                  "model": "openai/gpt-4.1",
                  "model_permaslug": "openai/gpt-4.1-2025-04-14",
                  "endpoint_id": "550e8400-e29b-41d4-a716-446655440000",
                  "provider_name": "OpenAI",
                  "prompt_tokens": 1,
                  "completion_tokens": 1,
                  "reasoning_tokens": 0,
                  "cached_tokens": 0,
                  "requests": 1,
                  "usage": 0.001,
                  "byok_usage_inference": 0
                },
                {
                  "date": "2026-01-12 00:00:00+00:00",
                  "model": "openai/gpt-4.1",
                  "model_permaslug": "openai/gpt-4.1-2025-04-14",
                  "endpoint_id": "550e8400-e29b-41d4-a716-446655440000",
                  "provider_name": "OpenAI",
                  "prompt_tokens": 1,
                  "completion_tokens": 1,
                  "reasoning_tokens": 0,
                  "cached_tokens": 0,
                  "requests": 1,
                  "usage": 0.001,
                  "byok_usage_inference": 0
                },
                {
                  "date": 1768262400,
                  "model": "openai/gpt-4.1",
                  "model_permaslug": "openai/gpt-4.1-2025-04-14",
                  "endpoint_id": "550e8400-e29b-41d4-a716-446655440000",
                  "provider_name": "OpenAI",
                  "prompt_tokens": 1,
                  "completion_tokens": 1,
                  "reasoning_tokens": 0,
                  "cached_tokens": 0,
                  "requests": 1,
                  "usage": 0.001,
                  "byok_usage_inference": 0
                }
              ]
            }
            """;
        var handler = new StubHttpMessageHandler(json);
        var source = new OpenRouterActivitySource(new HttpClient(handler), new OpenRouterUsageOptions
        {
            ManagementKey = "test-management-key",
            ApiKeyHash = "hash-with spaces"
        });

        var rows = await source.GetActivityAsync(CancellationToken.None);

        Assert.Equal(4, rows.Count);
        var row = rows[0];
        Assert.Equal(new DateOnly(2026, 1, 10), row.Date);
        Assert.Equal(new DateOnly(2026, 1, 11), rows[1].Date);
        Assert.Equal(new DateOnly(2026, 1, 12), rows[2].Date);
        Assert.Equal(new DateOnly(2026, 1, 13), rows[3].Date);
        Assert.Equal("openai/gpt-4.1", row.Model);
        Assert.Equal("550e8400-e29b-41d4-a716-446655440000", row.EndpointId);
        Assert.Equal(50, row.PromptTokens);
        Assert.Equal(125, row.CompletionTokens);
        Assert.Equal(0.015m, row.Usage);
        Assert.Equal(HttpMethod.Get, handler.Method);
        Assert.Equal("https://openrouter.ai/api/v1/activity?api_key_hash=hash-with%20spaces", handler.RequestUri);
        Assert.Equal("Bearer", handler.AuthorizationScheme);
        Assert.Equal("test-management-key", handler.AuthorizationParameter);
    }

    [Fact]
    public async Task UsageImporterIsIdempotentUpdatesRowsAndActivatesRealUsageReport()
    {
        await factory.ResetDatabaseAsync();
        await factory.UseDbAsync(async db =>
        {
            db.Tenants.Add(new Tenant
            {
                Id = PlatformIds.PlatformTenantId,
                Name = "Hermes Platform",
                Status = TenantStatus.Active,
                MonthlyQuotaAmount = 100m
            });
            db.ApiKeys.Add(new ApiKey
            {
                Id = Guid.NewGuid(),
                KeyHash = ApiKeyHasher.Hash(OwnerPilotIntegrationTests.OwnerKey),
                Prefix = OwnerPilotIntegrationTests.OwnerKey[..8],
                Role = ApiKeyRole.OwnerAdmin,
                CreatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        });

        var initial = ActivityRow(promptTokens: 100, completionTokens: 20, usage: 0.015m);
        var activity = new FakeOpenRouterActivitySource([initial]);
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<CoreBridge.Infrastructure.Persistence.CoreBridgeDbContext>();
        var importer = new OpenRouterUsageImporter(dbContext, activity, new OpenRouterUsageOptions());

        var first = await importer.ImportAsync(CancellationToken.None);
        Assert.Equal(new OpenRouterUsageImportResult(1, 1, 0, 0), first);

        var second = await importer.ImportAsync(CancellationToken.None);
        Assert.Equal(new OpenRouterUsageImportResult(1, 0, 0, 1), second);

        activity.Rows = [ActivityRow(promptTokens: 120, completionTokens: 25, usage: 0.020m)];
        var third = await importer.ImportAsync(CancellationToken.None);
        Assert.Equal(new OpenRouterUsageImportResult(1, 0, 1, 0), third);

        var imported = await dbContext.UsageLogs.AsNoTracking().SingleAsync(x => x.Source == "openrouter");
        Assert.Equal(PlatformIds.PlatformTenantId, imported.TenantId);
        Assert.Equal(120, imported.InputTokens);
        Assert.Equal(25, imported.OutputTokens);
        Assert.Equal(0.020m, imported.CostAmount);
        Assert.Equal("USD", imported.CostCurrency);
        Assert.Equal(new DateTimeOffset(2026, 1, 10, 0, 0, 0, TimeSpan.Zero), imported.OccurredAt);
        Assert.False(imported.IsSynthetic);
        Assert.False(string.IsNullOrWhiteSpace(imported.ExternalKey));
        Assert.Equal(64, imported.ExternalKey!.Length);

        await using var client = await factory.CreateMcpClientAsync(OwnerPilotIntegrationTests.OwnerKey);
        var result = await client.CallToolAsync("get_usage", new Dictionary<string, object?> { ["month"] = "2026-01" });
        var report = result.StructuredContent!.Value.Deserialize<UsageReport>(JsonOptions)!;
        var platform = report.Tenants.Single(x => x.TenantId == PlatformIds.PlatformTenantId);

        Assert.False(result.IsError ?? false);
        Assert.False(report.IsSynthetic);
        Assert.False(platform.IsSynthetic);
        Assert.Equal(120, platform.InputTokens);
        Assert.Equal(25, platform.OutputTokens);
        Assert.Equal(0.020m, platform.CostAmount);
    }

    private static OpenRouterActivityItem ActivityRow(long promptTokens, long completionTokens, decimal usage) => new(
        new DateOnly(2026, 1, 10),
        "openai/gpt-4.1",
        "openai/gpt-4.1-2025-04-14",
        "550e8400-e29b-41d4-a716-446655440000",
        "OpenAI",
        promptTokens,
        completionTokens,
        0,
        0,
        1,
        usage,
        0m);

    private sealed class FakeOpenRouterActivitySource(IReadOnlyList<OpenRouterActivityItem> rows) : IOpenRouterActivitySource
    {
        public IReadOnlyList<OpenRouterActivityItem> Rows { get; set; } = rows;

        public Task<IReadOnlyList<OpenRouterActivityItem>> GetActivityAsync(CancellationToken cancellationToken) =>
            Task.FromResult(Rows);
    }

    private sealed class StubHttpMessageHandler(string content) : HttpMessageHandler
    {
        public HttpMethod? Method { get; private set; }
        public string? RequestUri { get; private set; }
        public string? AuthorizationScheme { get; private set; }
        public string? AuthorizationParameter { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Method = request.Method;
            RequestUri = request.RequestUri?.OriginalString;
            AuthorizationScheme = request.Headers.Authorization?.Scheme;
            AuthorizationParameter = request.Headers.Authorization?.Parameter;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(content, Encoding.UTF8, "application/json")
            });
        }
    }
}
