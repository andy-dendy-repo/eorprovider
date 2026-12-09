using System.Linq.Expressions;
using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Infrastructure.Database;

/// <summary>A service with its own page at <c>/services/{Slug}</c>.</summary>
/// <param name="Slug">Seeded service slug (<see cref="ServiceSeed"/>), also the URL segment and the listing's <c>service</c> filter value.</param>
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

/// <summary>Provider count, lowest published price and last data change of one service page (sitemap, llms.txt).</summary>
/// <param name="LastUpdated">UTC date of the latest change among its providers; null without providers.</param>
/// <param name="IndexableProviderCount">Of <paramref name="ProviderCount"/>, providers whose own page is indexable (<see cref="SiteData.IsIndexable"/>).</param>
public sealed record ServicePageSummary(ServicePage Page, int ProviderCount, int? MinPriceUsd, DateOnly? LastUpdated, int IndexableProviderCount)
{
    /// <summary>Enough providers with an indexable page to be indexed (see <see cref="ServicePages.MinIndexableProviders"/>).</summary>
    public bool IsIndexable => ServicePages.IsIndexable(IndexableProviderCount);
}

/// <summary>
/// The service pages and the rules that pick their providers and prices, shared by the page, the sitemap and llms.txt so they
/// show the same numbers. A provider counts when it has a page (slug) and lists the service; its price is
/// <see cref="Provider.BasePriceUsd"/> on the EOR page (<see cref="ServicePage.UsesBasePrice"/>), else the lowest global published
/// price of the matching <see cref="ServiceKind"/> in the page's unit, in whole USD rounded up.
/// </summary>
public static class ServicePages
{
    /// <summary>
    /// Thin-page guard: with fewer providers whose own page is indexable (<see cref="SiteData.IsIndexable"/>) a service page is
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

    /// <param name="indexableProviderCount">Providers of the page whose own page is indexable (<see cref="SiteData.IsIndexable"/>).</param>
    public static bool IsIndexable(int indexableProviderCount) => indexableProviderCount >= MinIndexableProviders;

    /// <summary>Providers with a page that list the service.</summary>
    public static Expression<Func<Provider, bool>> Offering(ServicePage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        var serviceId = ServiceSeed.Id(page.Slug);
        return p => p.Slug != null && p.Services.Any(ps => ps.ServiceId == serviceId);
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

    /// <summary>US cents of a price row: the converted amount, else the amount when it is in USD.</summary>
    public static long? UsdMinor(long? amountUsdMinor, long? amountMinor, string? currency) =>
        amountUsdMinor ?? (currency == "USD" ? amountMinor : null);

    /// <summary>Whole US dollars, rounded up (as for <see cref="Provider.BasePriceUsd"/>).</summary>
    public static int WholeUsd(long usdMinor) => (int)Math.Min(int.MaxValue, Math.Ceiling(usdMinor / 100m));

    /// <summary>One summary per service page, in <see cref="All"/> order. DateTimeOffset cannot be aggregated in SQLite: reduced in memory.</summary>
    public static async Task<IReadOnlyList<ServicePageSummary>> LoadSummariesAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        var summaries = new List<ServicePageSummary>(All.Count);
        foreach (var page in All)
        {
            var providers = await db.Providers.AsNoTracking()
                .Where(Offering(page))
                .Select(p => new { p.Id, p.BasePriceUsd, p.CountriesCovered, p.UpdatedAt })
                .ToListAsync(cancellationToken);
            var indexable = providers.Count(p => SiteData.IsIndexable(p.BasePriceUsd, p.CountriesCovered));
            if (page.UsesBasePrice)
            {
                summaries.Add(new ServicePageSummary(
                    page,
                    providers.Count,
                    providers.Min(p => p.BasePriceUsd),
                    providers.Count == 0 ? null : DateOnly.FromDateTime(providers.Max(p => p.UpdatedAt).UtcDateTime),
                    indexable));
                continue;
            }

            var ids = providers.ConvertAll(p => p.Id);
            var prices = await db.ProviderPrices.AsNoTracking()
                .Where(f => ids.Contains(f.ProviderId))
                .Where(ComparablePrice(page))
                .Select(f => new { f.AmountUsdMinor, f.AmountMinor, f.Currency })
                .ToListAsync(cancellationToken);

            var minUsdMinor = prices.Select(f => UsdMinor(f.AmountUsdMinor, f.AmountMinor, f.Currency)).Min();
            summaries.Add(new ServicePageSummary(
                page,
                providers.Count,
                minUsdMinor is { } minor ? WholeUsd(minor) : null,
                providers.Count == 0 ? null : DateOnly.FromDateTime(providers.Max(p => p.UpdatedAt).UtcDateTime),
                indexable));
        }

        return summaries;
    }
}
