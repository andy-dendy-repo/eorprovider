namespace EorProvider.Api.Infrastructure.Web;

/// <summary>
/// Model of the shared <c>Features/Shared/_ProviderAdminTabs.cshtml</c> partial: the provider's header (name, Hidden badge,
/// Show/Hide form, public page and delete links) and its tab bar, with <see cref="ActiveTab"/> highlighted.
/// </summary>
/// <param name="ActiveTab">One of <see cref="ProviderAdminTabs.All"/>'s keys.</param>
public sealed record ProviderAdminHeader(int Id, string Name, string? Slug, bool IsVisible, string ActiveTab);

/// <summary>The provider tabs of the admin: key (the URL segment after <c>providers/{id}</c>, empty for Core) and label.</summary>
public static class ProviderAdminTabs
{
    public const string Core = "";
    public const string Services = "services";
    public const string Prices = "prices";
    public const string Countries = "countries";
    public const string Terms = "terms";
    public const string Ratings = "ratings";
    public const string Aliases = "aliases";

    public static IReadOnlyList<(string Key, string Label)> All { get; } =
    [
        (Core, "Core"), (Services, "Services"), (Prices, "Prices"), (Countries, "Countries"), (Terms, "Terms"), (Ratings, "Ratings"),
        (Aliases, "Aliases"),
    ];

    /// <summary>Relative admin URL of a tab, e.g. <c>providers/5/prices</c> (for <see cref="AdminSettings.Url"/>).</summary>
    public static string Url(int providerId, string tab) =>
        tab.Length == 0 ? $"providers/{providerId}" : $"providers/{providerId}/{tab}";

    /// <summary>Fixed notice texts for <c>?notice=</c> after a write (the page redirects back to its tab).</summary>
    public static string? Notice(string? code) => code switch
    {
        "added" => "Added. Public pages show the change now.",
        "saved" => "Saved. Public pages show the change now.",
        "deleted" => "Deleted. Public pages show the change now.",
        "shown" => "The provider is visible on the public site.",
        "hidden" => "The provider is hidden from the public site.",
        _ => null,
    };
}
