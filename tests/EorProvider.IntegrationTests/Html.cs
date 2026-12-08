using System.Text.Json;
using System.Text.RegularExpressions;

namespace EorProvider.IntegrationTests;

/// <summary>Small regex readers for the server-rendered pages (enough for head tags, H1 and JSON-LD; not a full HTML parser).</summary>
public static partial class Html
{
    public static string? Robots(string html) => MetaRobots().Match(html) is { Success: true } m ? m.Groups[1].Value : null;

    public static string? Canonical(string html) => CanonicalLink().Match(html) is { Success: true } m ? m.Groups[1].Value : null;

    public static int H1Count(string html) => H1().Count(html);

    /// <summary>The JSON-LD block, parsed (fails when it is missing or not valid JSON).</summary>
    public static JsonDocument JsonLd(string html)
    {
        var match = JsonLdScript().Match(html);
        match.Success.ShouldBeTrue("page has no JSON-LD script");
        return JsonDocument.Parse(match.Groups[1].Value);
    }

    /// <summary>Graph nodes of one schema.org type.</summary>
    public static IReadOnlyList<JsonElement> Nodes(JsonDocument jsonLd, string type) =>
        jsonLd.RootElement.GetProperty("@graph").EnumerateArray()
            .Where(node => node.GetProperty("@type").GetString() == type)
            .ToList();

    [GeneratedRegex("<meta name=\"robots\" content=\"([^\"]*)\"")]
    private static partial Regex MetaRobots();

    [GeneratedRegex("<link rel=\"canonical\" href=\"([^\"]*)\"")]
    private static partial Regex CanonicalLink();

    [GeneratedRegex("<h1[\\s>]")]
    private static partial Regex H1();

    [GeneratedRegex("<script type=\"application/ld\\+json\">(.*?)</script>", RegexOptions.Singleline)]
    private static partial Regex JsonLdScript();
}
