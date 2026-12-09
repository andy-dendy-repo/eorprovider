using System.Globalization;
using System.Text;

namespace EorProvider.Api.Features.Import.UpsertSourceItem;

/// <summary>
/// Maps what sources send for a country (alpha-2 or alpha-3 code, English name, or a known alias) to the alpha-2 code of a
/// row in <c>Countries</c>. Pure: built from the rows and <see cref="CountryAliases.All"/>; aliases whose target is not
/// one of the rows are ignored.
/// </summary>
public sealed class CountryResolver
{
    private readonly HashSet<string> _codes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _alpha3 = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _names = new(StringComparer.Ordinal);

    /// <param name="countries">The country rows: alpha-2 code, alpha-3 code and English name.</param>
    public CountryResolver(IEnumerable<(string Code, string Alpha3, string Name)> countries)
    {
        ArgumentNullException.ThrowIfNull(countries);
        foreach (var (code, alpha3, name) in countries)
        {
            var upper = code.ToUpperInvariant();
            _codes.Add(upper);
            _alpha3.TryAdd(alpha3.ToUpperInvariant(), upper);
            _names.TryAdd(Normalize(name), upper); // the first row wins on a clash
        }

        foreach (var (alias, code) in CountryAliases.All)
        {
            if (_codes.Contains(code))
            {
                _names.TryAdd(Normalize(alias), code); // a seeded name wins over an alias
            }
        }
    }

    /// <summary>The alpha-2 code for <paramref name="value"/>, or null when it matches no country.</summary>
    public string? Resolve(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var trimmed = value.Trim();
        if (trimmed.Length is 2 or 3 && trimmed.All(char.IsAsciiLetter))
        {
            var upper = trimmed.ToUpperInvariant();
            if (_codes.Contains(upper))
            {
                return upper;
            }

            if (_alpha3.TryGetValue(upper, out var fromAlpha3))
            {
                return fromAlpha3;
            }
        }

        return _names.TryGetValue(Normalize(trimmed), out var fromName) ? fromName : null;
    }

    /// <summary>
    /// Match key for a country name: lower-case, accents removed (NFKD), "&amp;" → "and", "st"/"st." → "saint",
    /// hyphens and slashes → spaces, other punctuation dropped, whitespace collapsed, a leading "the" dropped.
    /// "  St. Kitts &amp; Nevis " → "saint kitts and nevis"; "Côte d’Ivoire" → "cote divoire"; "U.S.A." → "usa".
    /// </summary>
    public static string Normalize(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var builder = new StringBuilder(value.Length);
        foreach (var c in value.Normalize(NormalizationForm.FormKD))
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(c);
            if (category == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsLetterOrDigit(c))
            {
                builder.Append(char.ToLowerInvariant(c));
            }
            else if (c == '&')
            {
                builder.Append(" and ");
            }
            else if (char.IsWhiteSpace(c) || category == UnicodeCategory.DashPunctuation || c is '/' or '_')
            {
                builder.Append(' ');
            }

            // Other punctuation and symbols (.,'’()) are dropped: "U.S.A." → "usa", "Korea, Republic of" → "korea republic of".
        }

        var words = builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < words.Length; i++)
        {
            if (words[i] == "st")
            {
                words[i] = "saint";
            }
        }

        var start = words.Length > 1 && words[0] == "the" ? 1 : 0;
        return string.Join(' ', words, start, words.Length - start);
    }
}
