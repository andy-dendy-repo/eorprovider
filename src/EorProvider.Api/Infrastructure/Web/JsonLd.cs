using System.Collections;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EorProvider.Api.Infrastructure.Web;

/// <summary>
/// Builds schema.org JSON-LD with System.Text.Json. The default encoder escapes <c>&lt;</c> and <c>&gt;</c>, so the output is
/// safe inside a <c>&lt;script&gt;</c> tag; never build JSON-LD by string concatenation.
/// </summary>
public static class JsonLd
{
    private static readonly JsonSerializerOptions Options = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>A node with <c>@type</c> first. Null values and empty collections are left out (ignore conditions do not apply to dictionaries).</summary>
    public static Dictionary<string, object?> Node(string type, params (string Key, object? Value)[] properties)
    {
        ArgumentNullException.ThrowIfNull(properties);
        var node = new Dictionary<string, object?> { ["@type"] = type };
        foreach (var (key, value) in properties)
        {
            if (value is null || value is ICollection { Count: 0 })
            {
                continue;
            }

            node[key] = value;
        }

        return node;
    }

    /// <summary>Serializes <c>{"@context": "https://schema.org", "@graph": [...]}</c>; null nodes are skipped.</summary>
    public static string Graph(IEnumerable<object?> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        var graph = new Dictionary<string, object?>
        {
            ["@context"] = "https://schema.org",
            ["@graph"] = nodes.Where(node => node is not null).ToList(),
        };
        return JsonSerializer.Serialize(graph, Options);
    }
}
