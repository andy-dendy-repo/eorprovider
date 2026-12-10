using System.Linq.Expressions;

namespace EorProvider.Api.Domain;

/// <summary>A service with its own page at <c>/services/{Slug}</c>.</summary>
/// <param name="Slug">Seeded service slug (<see cref="Service.Slug"/>), also the URL segment and the listing's <c>service</c> filter value.</param>
/// <param name="NavName">Link text in the site navigation, e.g. "Global payroll".</param>
/// <param name="PriceService">Price rows that count as this service's price.</param>
/// <param name="PricePeriod">The only price unit compared on the page (other units are not comparable).</param>
public sealed record ServicePage(string Slug, string NavName, ServiceKind PriceService, PricePeriod PricePeriod)
{
    /// <summary>Site path, e.g. <c>/services/peo</c>.</summary>
    public string Path => "/services/" + Slug;

    /// <summary>
    /// True for the EOR page: a provider's price is <see cref="Provider.BasePriceUsd"/>, the number the listing, provider page and
    /// API show, so they all agree; price rows only supply the as-stated text and check date.
    /// </summary>
    public bool UsesBasePrice => PriceService == ServiceKind.Eor && PricePeriod == PricePeriod.PerEmployeeMonth;
}

/// <summary>
/// The service pages and the rules that pick their providers and prices, shared by the page, the sitemap and llms.txt so they
/// show the same numbers. A provider counts when it has a page (slug) and lists the service; its price is
/// <see cref="Provider.BasePriceUsd"/> on the EOR page (<see cref="ServicePage.UsesBasePrice"/>), else the lowest global published
/// price of the matching <see cref="ServiceKind"/> in the page's unit, in whole USD rounded up (<see cref="PriceRules"/>).
/// </summary>
public static class ServicePages
{
    /// <summary>
    /// Thin-page guard: with fewer providers whose own page is indexable (<see cref="Provider.IsIndexable"/>) a service page is
    /// <c>noindex</c> and left out of the sitemap and llms.txt. The page itself still lists every provider with the service.
    /// </summary>
    public const int MinIndexableProviders = 3;

    public static IReadOnlyList<ServicePage> All { get; } =
    [
        new("employer-of-record", "Employer of Record", ServiceKind.Eor, PricePeriod.PerEmployeeMonth),
        new("contractor-of-record", "Contractor of record", ServiceKind.ContractorOfRecord, PricePeriod.PerContractorMonth),
        new("global-payroll", "Global payroll", ServiceKind.GlobalPayroll, PricePeriod.PerEmployeeMonth),
        new("peo", "PEO", ServiceKind.Peo, PricePeriod.PerEmployeeMonth),
    ];

    private static readonly Dictionary<string, ServicePage> BySlug = All.ToDictionary(p => p.Slug, StringComparer.OrdinalIgnoreCase);

    /// <summary>The page for a slug (case-insensitive); null for other services and unknown values. Legacy aliases are not resolved.</summary>
    public static ServicePage? Find(string? slug) => slug is not null && BySlug.TryGetValue(slug, out var page) ? page : null;

    /// <param name="indexableProviderCount">Providers of the page whose own page is indexable (<see cref="Provider.IsIndexable"/>).</param>
    public static bool IsIndexable(int indexableProviderCount) => indexableProviderCount >= MinIndexableProviders;

    /// <summary>Providers with a page that list the service.</summary>
    public static Expression<Func<Provider, bool>> Offering(ServicePage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        var slug = page.Slug;
        return p => p.Slug != null && p.Services.Any(ps => ps.Service!.Slug == slug);
    }

    /// <summary>Global published price rows of the service in the page's unit with a USD amount.</summary>
    public static Expression<Func<ProviderPrice, bool>> ComparablePrice(ServicePage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        var service = page.PriceService;
        var period = page.PricePeriod;
        return f => f.Service == service && f.Status == PriceStatus.Published && f.Period == period && f.CountryCode == null
            && (f.AmountUsdMinor != null || (f.Currency == "USD" && f.AmountMinor != null));
    }
}
