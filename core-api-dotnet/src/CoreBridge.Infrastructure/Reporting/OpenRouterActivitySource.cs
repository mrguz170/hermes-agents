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
        ParseActivityDate(item),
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

    private static DateOnly ParseActivityDate(JsonElement item)
    {
        if (!item.TryGetProperty("date", out var value))
            throw new InvalidOperationException("OpenRouter activity item does not contain a date.");

        if (value.ValueKind == JsonValueKind.String)
        {
            var text = (value.GetString() ?? string.Empty).Trim();
            if (DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                return date;
            if (text.Length >= 10 && text[4] == '-' && text[7] == '-' &&
                DateOnly.TryParseExact(text[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var datePrefix))
                return datePrefix;
            if (DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var timestamp))
                return DateOnly.FromDateTime(timestamp.UtcDateTime);
        }
        else if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var unixTime))
        {
            if (unixTime is >= 19_000_101 and <= 99_991_231 &&
                DateOnly.TryParseExact(unixTime.ToString("D8", CultureInfo.InvariantCulture), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var compactDate))
                return compactDate;

            var timestamp = unixTime > 999_999_999_999
                ? DateTimeOffset.FromUnixTimeMilliseconds(unixTime)
                : DateTimeOffset.FromUnixTimeSeconds(unixTime);
            return DateOnly.FromDateTime(timestamp.UtcDateTime);
        }

        var rawValue = value.GetRawText();
        if (rawValue.Length > 80) rawValue = rawValue[..80];
        throw new InvalidOperationException($"OpenRouter activity item has an invalid date: {rawValue}.");
    }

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
