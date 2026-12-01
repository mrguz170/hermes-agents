using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using CoreBridge.Application.Reporting;

namespace CoreBridge.Infrastructure.Reporting;

public sealed class OpenRouterActivitySource(HttpClient httpClient, OpenRouterUsageOptions options) : IOpenRouterActivitySource
{
    public async Task<IReadOnlyList<OpenRouterActivityItem>> GetActivityAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.ManagementKey))
            throw new InvalidOperationException("OpenRouterUsage:ManagementKey is required to import activity.");

        using var request = new HttpRequestMessage(HttpMethod.Get, BuildUri());
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ManagementKey);
        using var response = await httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"OpenRouter activity endpoint returned {(int)response.StatusCode} {response.StatusCode}.");

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        if (!document.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException("OpenRouter activity response does not contain a data array.");

        return data.EnumerateArray().Select(ParseActivityItem).ToList();
    }

    private Uri BuildUri()
    {
        var url = $"{options.BaseUrl.TrimEnd('/')}/api/v1/activity";
        if (!string.IsNullOrWhiteSpace(options.ApiKeyHash))
            url += $"?api_key_hash={Uri.EscapeDataString(options.ApiKeyHash.Trim())}";
        return new Uri(url, UriKind.Absolute);
    }

    internal static OpenRouterActivityItem ParseActivityItem(JsonElement item) => new(
        DateOnly.TryParseExact(GetString(item, "date"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : throw new InvalidOperationException("OpenRouter activity item has an invalid date."),
        GetString(item, "model"),
        GetString(item, "model_permaslug"),
        GetString(item, "endpoint_id"),
        GetString(item, "provider_name"),
        GetInt64(item, "prompt_tokens"),
        GetInt64(item, "completion_tokens"),
        GetInt64(item, "reasoning_tokens"),
        GetInt64(item, "cached_tokens"),
        GetInt64(item, "requests"),
        GetDecimal(item, "usage"),
        GetDecimal(item, "byok_usage_inference"));

    private static string GetString(JsonElement item, string property) =>
        item.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;

    private static long GetInt64(JsonElement item, string property)
    {
        if (!item.TryGetProperty(property, out var value))
            return 0;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number))
            return number;
        if (value.ValueKind == JsonValueKind.String && long.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
            return parsed;
        return 0;
    }

    private static decimal GetDecimal(JsonElement item, string property)
    {
        if (!item.TryGetProperty(property, out var value))
            return 0m;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var number))
            return number;
        if (value.ValueKind == JsonValueKind.String && decimal.TryParse(value.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed))
            return parsed;
        return 0m;
    }
}
