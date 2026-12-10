namespace EorProvider.Api.Infrastructure.Web;

/// <summary>
/// Collects field errors while an admin handler normalizes its input (camelCase field names, the JSON names of the input
/// record). The helpers trim, turn empty strings into null and check one rule each; handlers own the rules that need the
/// database.
/// </summary>
public sealed class AdminErrors
{
    private readonly Dictionary<string, List<string>> _errors = [];

    public bool Any => _errors.Count > 0;

    public IReadOnlyDictionary<string, string[]> Result => _errors.ToDictionary(e => e.Key, e => e.Value.ToArray());

    public void Add(string field, string message)
    {
        if (!_errors.TryGetValue(field, out var messages))
        {
            _errors[field] = messages = [];
        }

        messages.Add(message);
    }

    /// <summary>Trimmed text, null when empty; an error when required and empty or longer than <paramref name="maxLength"/>.</summary>
    public string? Text(string? value, string field, int maxLength, bool required = false, string requiredMessage = "Required.")
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            if (required)
            {
                Add(field, requiredMessage);
            }

            return null;
        }

        if (trimmed.Length > maxLength)
        {
            Add(field, $"At most {maxLength} characters.");
        }

        return trimmed;
    }

    /// <summary>Optional absolute http(s) URL (<see cref="Display.HttpUrl"/>).</summary>
    public string? Url(string? value, string field, int maxLength)
    {
        var text = Text(value, field, maxLength);
        if (text is not null && Display.HttpUrl(text) is null)
        {
            Add(field, "Enter an absolute http:// or https:// URL.");
        }

        return text;
    }

    /// <summary>Optional ISO 4217 currency code: three ASCII letters, returned upper-case.</summary>
    public string? Currency(string? value, string field)
    {
        var text = Text(value, field, 3)?.ToUpperInvariant();
        if (text is not null && (text.Length != 3 || !text.All(char.IsAsciiLetterUpper)))
        {
            Add(field, "Must be 3 letters (ISO 4217), e.g. USD.");
        }

        return text;
    }

    /// <summary>A required enum by name, case-insensitive (numbers, combinations and undefined names are rejected).</summary>
    public TEnum? EnumValue<TEnum>(string? value, string field)
        where TEnum : struct, System.Enum
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            Add(field, "Required.");
            return null;
        }

        return Parse<TEnum>(value, field);
    }

    /// <summary>An optional enum by name, case-insensitive; empty → <paramref name="fallback"/> (also returned after an error).</summary>
    public TEnum EnumValue<TEnum>(string? value, string field, TEnum fallback)
        where TEnum : struct, System.Enum =>
        string.IsNullOrWhiteSpace(value) ? fallback : Parse<TEnum>(value, field) ?? fallback;

    /// <summary>An error when <paramref name="value"/> is set and outside <paramref name="min"/>..<paramref name="max"/>.</summary>
    public void Range(long? value, string field, long min, long max)
    {
        if (value < min || value > max)
        {
            Add(field, $"Must be between {min} and {max}.");
        }
    }

    private TEnum? Parse<TEnum>(string value, string field)
        where TEnum : struct, System.Enum
    {
        if (TryParseEnum<TEnum>(value, out var parsed))
        {
            return parsed;
        }

        Add(field, $"Use one of: {string.Join(", ", System.Enum.GetNames<TEnum>())}.");
        return null;
    }

    /// <summary>Same rule as the import: by name, case-insensitive; numbers, combinations and undefined names are rejected.</summary>
    public static bool TryParseEnum<TEnum>(string? value, out TEnum result)
        where TEnum : struct, System.Enum
    {
        result = default;
        var trimmed = value?.Trim();
        return !string.IsNullOrEmpty(trimmed)
            && char.IsAsciiLetter(trimmed[0])
            && !trimmed.Contains(',', StringComparison.Ordinal)
            && System.Enum.TryParse(trimmed, ignoreCase: true, out result)
            && System.Enum.IsDefined(result);
    }
}
