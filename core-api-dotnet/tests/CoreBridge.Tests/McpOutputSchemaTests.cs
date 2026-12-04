using System.Text.Json;
using CoreBridge.Domain.Entities;
using CoreBridge.Domain.Enums;
using CoreBridge.Infrastructure.Authentication;
using Microsoft.EntityFrameworkCore;

namespace CoreBridge.Tests;

public sealed class McpOutputSchemaTests(CoreBridgeFactory factory) : IClassFixture<CoreBridgeFactory>
{
    private const string OwnerKey = "owner-schema-test-key-0123456789abcdef0123456789";

    [Fact]
    public async Task AllToolOutputSchemasAreTotalAndDoNotExposeNullableProperties()
    {
        await factory.ResetDatabaseAsync();
        await factory.UseDbAsync(async db =>
        {
            db.ApiKeys.Add(new ApiKey
            {
                Id = Guid.NewGuid(),
                KeyHash = ApiKeyHasher.Hash(OwnerKey),
                Prefix = OwnerKey[..8],
                Role = ApiKeyRole.OwnerAdmin,
                Audience = ApiKeyAudience.Platform,
                RoleId = CoreBridge.Domain.SystemRoles.OwnerAdminId,
                CreatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        });

        await using var client = await factory.CreateMcpClientAsync(OwnerKey);
        var tools = await client.ListToolsAsync();

        Assert.NotEmpty(tools);
        foreach (var tool in tools)
        {
            var schema = tool.ProtocolTool.OutputSchema ?? throw new Xunit.Sdk.XunitException($"{tool.Name} no expone output schema.");
            AssertTotalSchema(schema, schema, tool.Name, []);
        }
    }

    private static void AssertTotalSchema(JsonElement root, JsonElement schema, string path, HashSet<string> visiting)
    {
        schema = ResolveReference(root, schema);
        AssertDoesNotAllowNull(schema, path);

        if (schema.TryGetProperty("items", out var items))
            AssertTotalSchema(root, items, path + "[]", visiting);

        if (!schema.TryGetProperty("properties", out var properties))
            return;

        var signature = schema.GetRawText();
        if (!visiting.Add(signature))
            return;
        try
        {
            var required = schema.TryGetProperty("required", out var requiredElement)
                ? requiredElement.EnumerateArray().Select(x => x.GetString()).ToHashSet()
                : [];
            foreach (var property in properties.EnumerateObject())
            {
                var propertyPath = $"{path}.{property.Name}";
                Assert.Contains(property.Name, required);
                AssertTotalSchema(root, property.Value, propertyPath, visiting);
            }
        }
        finally
        {
            visiting.Remove(signature);
        }
    }

    private static JsonElement ResolveReference(JsonElement root, JsonElement schema)
    {
        if (!schema.TryGetProperty("$ref", out var reference))
            return schema;
        var value = reference.GetString() ?? string.Empty;
        if (!value.StartsWith("#/", StringComparison.Ordinal))
            throw new Xunit.Sdk.XunitException($"Referencia de schema no soportada: {value}");
        var current = root;
        foreach (var segment in value[2..].Split('/'))
            current = current.GetProperty(segment);
        return current;
    }

    private static void AssertDoesNotAllowNull(JsonElement schema, string path)
    {
        if (schema.TryGetProperty("type", out var type) && type.ValueKind == JsonValueKind.Array)
            Assert.DoesNotContain(type.EnumerateArray(), x => x.GetString() == "null");
        foreach (var unionKeyword in new[] { "anyOf", "oneOf" })
        {
            if (!schema.TryGetProperty(unionKeyword, out var union))
                continue;
            Assert.DoesNotContain(union.EnumerateArray(), x =>
                x.TryGetProperty("type", out var unionType) && unionType.ValueKind == JsonValueKind.String && unionType.GetString() == "null");
        }
    }
}
