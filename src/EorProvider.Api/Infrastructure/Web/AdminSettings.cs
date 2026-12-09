using System.Text.RegularExpressions;

namespace EorProvider.Api.Infrastructure.Web;

/// <summary>
/// The secret URL prefix of the admin pages, from config <c>Admin:Path</c> (e.g. <c>k3x-admin-9q</c> → <c>/k3x-admin-9q/</c>).
/// Missing or empty: the admin pages have no routes. Set but invalid: startup fails.
/// </summary>
public sealed partial class AdminSettings
{
    /// <summary>
    /// First path segments the app already uses that the pattern would allow (case-insensitive); the admin path may not shadow
    /// them. Shorter ones (api, swagger, about, ...) and files (robots.txt, ...) are already refused by the pattern.
    /// deploy.yml checks the same list.
    /// </summary>
    public static IReadOnlySet<string> ReservedSegments { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "providers", "services", "not-found", "developers",
    };

    public AdminSettings(string? path)
    {
        var trimmed = path?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return;
        }

        if (!PathPattern().IsMatch(trimmed))
        {
            throw new InvalidOperationException(
                "Admin:Path must be 8 to 64 characters of letters, digits, '-' or '_' (one path segment, no slashes).");
        }

        if (ReservedSegments.Contains(trimmed))
        {
            throw new InvalidOperationException($"Admin:Path must not be '{trimmed}': the site already uses that path.");
        }

        Path = trimmed;
    }

    /// <summary>The validated path segment (no slashes); null when the admin pages are off.</summary>
    public string? Path { get; }

    /// <summary>True when a valid admin path is configured.</summary>
    public bool Enabled => Path is not null;

    /// <summary>The admin root without trailing slash, e.g. <c>/k3x-admin-9q</c>. Also the admin cookie's path.</summary>
    public string Root => "/" + (Path ?? throw new InvalidOperationException("Admin:Path is not set."));

    /// <summary>An admin URL, e.g. <c>Url("providers/new")</c> → <c>/k3x-admin-9q/providers/new</c>; <c>Url()</c> is the admin home.</summary>
    public string Url(string relative = "") => Root + "/" + relative.TrimStart('/');

    /// <summary>
    /// Whether <paramref name="url"/> is the admin home or below it (exact case, as the cookie path is case-sensitive; no
    /// <c>..</c> segments, which would resolve outside the admin area).
    /// </summary>
    public bool IsAdminUrl(string? url) =>
        Enabled && url is not null && !url.Contains("..", StringComparison.Ordinal)
        && (url == Root || url.StartsWith(Root + "/", StringComparison.Ordinal) || url.StartsWith(Root + "?", StringComparison.Ordinal));

    [GeneratedRegex("^[A-Za-z0-9_-]{8,64}$", RegexOptions.CultureInvariant)]
    private static partial Regex PathPattern();
}
