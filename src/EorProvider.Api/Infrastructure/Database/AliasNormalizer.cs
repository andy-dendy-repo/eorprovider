using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace EorProvider.Api.Infrastructure.Database;

/// <summary>Pure helpers that turn provider names into match keys (aliases) and URL slugs; shared by the import and the admin.</summary>
public static partial class AliasNormalizer
{
    /// <summary>Lower-case, trimmed, inner whitespace collapsed to one space. "  Deel   Inc " → "deel inc".</summary>
    public static string Normalize(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return Whitespace().Replace(value.Trim(), " ").ToLowerInvariant();
    }

    /// <summary>ASCII lower-case words joined by '-', accents removed. "Rémote & Co." → "remote-co". Empty input → "".</summary>
    public static string Slugify(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var builder = new StringBuilder(value.Length);
        var pendingDash = false;
        foreach (var c in value.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsAsciiLetterOrDigit(c))
            {
                if (pendingDash && builder.Length > 0)
                {
                    builder.Append('-');
                }

                builder.Append(char.ToLowerInvariant(c));
                pendingDash = false;
            }
            else
            {
                pendingDash = true;
            }
        }

        return builder.ToString();
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
