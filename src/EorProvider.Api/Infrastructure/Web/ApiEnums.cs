using System.Text.Json;

namespace EorProvider.Api.Infrastructure.Web;

/// <summary>
/// Enum values as the admin API writes them: kebab-case strings (<c>OwnedEntities</c> → <c>owned-entities</c>). Parsing is a
/// whitelist over the defined values and also accepts the C# name, case-insensitive; numbers are never accepted.
/// </summary>
public static class ApiEnums
{
    /// <summary>The kebab-case name of <paramref name="value"/>.</summary>
    public static string Name<TEnum>(TEnum value)
        where TEnum : struct, Enum =>
        JsonNamingPolicy.KebabCaseLower.ConvertName(value.ToString());

    /// <summary>Every defined value's kebab-case name, in declaration order (e.g. for "use one of" messages and selects).</summary>
    public static IReadOnlyList<string> Names<TEnum>()
        where TEnum : struct, Enum =>
        Enum.GetValues<TEnum>().Select(Name).ToArray();

    /// <summary>Parses a kebab-case or C# name (trimmed, case-insensitive) of a defined value.</summary>
    public static bool TryParse<TEnum>(string? value, out TEnum result)
        where TEnum : struct, Enum
    {
        result = default;
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return false;
        }

        foreach (var candidate in Enum.GetValues<TEnum>())
        {
            if (string.Equals(Name(candidate), trimmed, StringComparison.OrdinalIgnoreCase)
                || string.Equals(candidate.ToString(), trimmed, StringComparison.OrdinalIgnoreCase))
            {
                result = candidate;
                return true;
            }
        }

        return false;
    }
}
