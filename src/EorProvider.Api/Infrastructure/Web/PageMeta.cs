namespace EorProvider.Api.Infrastructure.Web;

/// <summary>
/// Head tags for one page, rendered by <c>Features/Shared/_Layout.cshtml</c>. Pages put it in
/// <c>ViewData[PageMeta.ViewDataKey]</c>.
/// </summary>
/// <param name="Title">Full <c>&lt;title&gt;</c>, e.g. "Deel EOR pricing and coverage (2026) | EOR Provider".</param>
/// <param name="Description">Meta description: the page's answer sentence (120-160 chars).</param>
/// <param name="CanonicalPath">Site path without query string, e.g. <c>/providers/deel</c>; null = no canonical (error pages).</param>
public sealed record PageMeta(string Title, string Description, string? CanonicalPath)
{
    public const string ViewDataKey = "Meta";
    public const string IndexRobots = "index, follow, max-snippet:-1, max-image-preview:large";
    public const string NoIndexRobots = "noindex, follow";

    /// <summary>
    /// <c>ViewData</c> key: when <c>true</c>, the layout renders <c>&lt;main&gt;</c> without a container so the page can lay out
    /// full-width bands with its own containers (the home page).
    /// </summary>
    public const string FullBleedKey = "FullBleed";

    private const string TitleSuffix = " | " + SiteSettings.SiteName;

    public string Robots { get; init; } = IndexRobots;

    public string OgType { get; init; } = "website";

    /// <summary>Serialized JSON-LD from <see cref="JsonLd.Graph"/>; rendered unencoded inside <c>&lt;script type="application/ld+json"&gt;</c>.</summary>
    public string? JsonLd { get; init; }

    /// <summary>Date the data behind the page last changed; shown in the footer when set.</summary>
    public DateOnly? DataUpdated { get; init; }

    /// <summary>Title without the " | EOR Provider" suffix, for Open Graph.</summary>
    public string OgTitle => Title.EndsWith(TitleSuffix, StringComparison.Ordinal) ? Title[..^TitleSuffix.Length] : Title;
}
