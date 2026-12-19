namespace EorProvider.Api.Features.Providers.GetProvider;

/// <summary>
/// Provider page slugs that no longer exist but still get search traffic, mapped to the local path that answers the same
/// question. <see cref="ProviderPageModel"/> redirects them permanently; every other unknown slug stays 404. The JSON API is
/// not affected.
/// </summary>
public static class RetiredProviderSlugs
{
    private static readonly Dictionary<string, string> Targets = new(StringComparer.OrdinalIgnoreCase)
    {
        ["employer-of-record-netherlands"] = "/services/employer-of-record",
    };

    /// <summary>The redirect target of a retired slug; null for any other slug.</summary>
    public static string? Target(string? slug) => slug is not null && Targets.TryGetValue(slug, out var path) ? path : null;
}
