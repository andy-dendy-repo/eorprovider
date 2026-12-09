namespace EorProvider.Api.Infrastructure.Web;

/// <summary>
/// Collects validation errors by field (the JSON property name, e.g. <c>sourceUrl</c>) and normalizes input on the way: strings
/// trimmed (empty → null), enums parsed through <see cref="ApiEnums"/>. Shared by the admin API handlers and their pages.
/// </summary>
public sealed class FieldErrors
{
    private readonly Dictionary<string, List<string>> _errors = new(StringComparer.Ordinal);

    public bool Any => _errors.Count > 0;

    public void Add(string field, string message)
    {
        if (!_errors.TryGetValue(field, out var messages))
        {
            _errors[field] = messages = [];
        }

        messages.Add(message);
    }

    /// <summary>The errors in the shape of <c>TypedResults.ValidationProblem</c>.</summary>
    public Dictionary<string, string[]> ToDictionary() =>
        _errors.ToDictionary(e => e.Key, e => e.Value.ToArray(), StringComparer.Ordinal);

    /// <summary>Trimmed text (empty → null) of at most <paramref name="maxLength"/> characters.</summary>
    public string? Text(string? value, string field, int maxLength, bool required = false)
    {
        var trimmed = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        if (trimmed is null)
        {
            if (required)
            {
                Add(field, "Required.");
            }

            return null;
        }

        if (trimmed.Length > maxLength)
        {
            Add(field, $"At most {maxLength} characters.");
        }

        return trimmed;
    }

    /// <summary>An absolute http(s) URL of at most <paramref name="maxLength"/> characters (empty → null).</summary>
    public string? HttpUrl(string? value, string field, int maxLength)
    {
        var url = Text(value, field, maxLength);
        if (url is not null && Display.HttpUrl(url) is null)
        {
            Add(field, "Enter an absolute http:// or https:// URL.");
        }

        return url;
    }

    /// <summary>A defined enum value by kebab-case or C# name; <paramref name="fallback"/> when empty and not required.</summary>
    public TEnum Enum<TEnum>(string? value, string field, TEnum fallback, bool required = false)
        where TEnum : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            if (required)
            {
                Add(field, $"Required. Use one of: {string.Join(", ", ApiEnums.Names<TEnum>())}.");
            }

            return fallback;
        }

        if (!ApiEnums.TryParse<TEnum>(value, out var parsed))
        {
            Add(field, $"Use one of: {string.Join(", ", ApiEnums.Names<TEnum>())}.");
            return fallback;
        }

        return parsed;
    }
}
