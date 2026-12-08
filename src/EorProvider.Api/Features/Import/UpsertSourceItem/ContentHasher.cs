using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace EorProvider.Api.Features.Import.UpsertSourceItem;

/// <summary>The canonical JSON of a provider payload and its SHA-256 (lowercase hex).</summary>
public sealed record CanonicalContent(string Json, string Hash);

/// <summary>
/// Pure: canonical JSON of a provider payload → SHA-256. Object keys are sorted, strings trimmed, numbers written
/// without trailing zeros, nulls/empty strings/empty lists dropped, and list items sorted by their own canonical JSON
/// (a total order; the validator rejects duplicate natural keys). Same data in a different order or with extra whitespace gives the same hash.
/// </summary>
public static class ContentHasher
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public static CanonicalContent Compute(ProviderRequest provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        var node = Canonicalize(JsonSerializer.SerializeToNode(provider, SerializerOptions)) ?? new JsonObject();
        var json = node.ToJsonString();
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
        return new CanonicalContent(json, hash);
    }

    public static string Hash(ProviderRequest provider) => Compute(provider).Hash;

    private static JsonNode? Canonicalize(JsonNode? node) => node switch
    {
        JsonObject obj => CanonicalizeObject(obj),
        JsonArray array => CanonicalizeArray(array),
        JsonValue value => CanonicalizeValue(value),
        _ => null,
    };

    private static JsonObject CanonicalizeObject(JsonObject obj)
    {
        var result = new JsonObject();
        foreach (var (key, value) in obj.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            var canonical = Canonicalize(value);
            if (canonical is null or JsonArray { Count: 0 })
            {
                continue;
            }

            result[key] = canonical;
        }

        return result;
    }

    private static JsonArray CanonicalizeArray(JsonArray array)
    {
        var items = array
            .Select(Canonicalize)
            .OfType<JsonNode>()
            .Select(item => (Item: item, Sort: item.ToJsonString()))
            .OrderBy(x => x.Sort, StringComparer.Ordinal)
            .Select(x => x.Item)
            .ToArray();
        return new JsonArray(items);
    }

    private static JsonValue? CanonicalizeValue(JsonValue value)
    {
        switch (value.GetValueKind())
        {
            case JsonValueKind.String:
                var text = value.GetValue<string>().Trim();
                return text.Length == 0 ? null : JsonValue.Create(text);
            case JsonValueKind.Number when value.TryGetValue(out decimal number):
                return JsonValue.Create(number / 1.000000000000000000000000000000000m); // drops trailing zeros: 4.50 → 4.5
            case JsonValueKind.True:
                return JsonValue.Create(true);
            case JsonValueKind.False:
                return JsonValue.Create(false);
            default:
                return null;
        }
    }
}
