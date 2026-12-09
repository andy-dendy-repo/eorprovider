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

    /// <summary>
    /// Text of every table cell (<c>td</c> or row <c>th</c>) with this <c>data-label</c>, in document order:
    /// HTML-decoded, tags stripped, whitespace collapsed.
    /// </summary>
    public static IReadOnlyList<string> CellTexts(string html, string label) =>
        LabelledCell().Matches(html)
            .Where(m => System.Net.WebUtility.HtmlDecode(m.Groups["label"].Value) == label)
            .Select(m => Text(m.Groups["body"].Value))
            .ToList();

    /// <summary>All <c>data-label</c> values of the cells in one row, in order.</summary>
    public static IReadOnlyList<string> CellLabels(string rowHtml) =>
        LabelledCell().Matches(rowHtml).Select(m => System.Net.WebUtility.HtmlDecode(m.Groups["label"].Value)).ToList();

    /// <summary>The slice from the first <paramref name="start"/> to the next <paramref name="end"/> after it (fails when missing).</summary>
    public static string Slice(string html, string start, string end)
    {
        var from = html.IndexOf(start, StringComparison.Ordinal);
        from.ShouldBeGreaterThan(-1, $"page has no {start}");
        var to = html.IndexOf(end, from, StringComparison.Ordinal);
        to.ShouldBeGreaterThan(-1, $"no {end} after {start}");
        return html[from..(to + end.Length)];
    }

    /// <summary>HTML-decoded text with tags stripped and whitespace collapsed.</summary>
    public static string Text(string fragment) =>
        Whitespace().Replace(System.Net.WebUtility.HtmlDecode(Tag().Replace(fragment, " ")), " ").Trim();

    [GeneratedRegex("<(?<tag>td|th)\\b[^>]*\\bdata-label=\"(?<label>[^\"]*)\"[^>]*>(?<body>(?:(?!</\\k<tag>>).)*)</\\k<tag>>", RegexOptions.Singleline)]
    private static partial Regex LabelledCell();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tag();

    [GeneratedRegex("\\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex("<meta name=\"robots\" content=\"([^\"]*)\"")]
    private static partial Regex MetaRobots();

    [GeneratedRegex("<link rel=\"canonical\" href=\"([^\"]*)\"")]
    private static partial Regex CanonicalLink();

    [GeneratedRegex("<h1[\\s>]")]
    private static partial Regex H1();

    [GeneratedRegex("<script type=\"application/ld\\+json\">(.*?)</script>", RegexOptions.Singleline)]
    private static partial Regex JsonLdScript();
}
