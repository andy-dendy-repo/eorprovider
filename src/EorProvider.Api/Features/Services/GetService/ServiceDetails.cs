using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.Api.Features.Services.GetService;

/// <summary>A provider listing the service, with its price (see <see cref="ServicePages"/>).</summary>
/// <param name="PriceUsd">Whole USD in the page's unit: the provider's base EOR price on the EOR page, else the lowest global published
/// price; null when none is published.</param>
/// <param name="PriceAsStated">That price as the vendor states it, if recorded.</param>
/// <param name="PriceCheckedOn">Check date of that price row, if any.</param>
public sealed record ServiceProviderRow(
    string Slug,
    string Name,
    int? PriceUsd,
    string? PriceAsStated,
    DateOnly? PriceCheckedOn,
    int? CountriesCovered,
    EntityModel EntityModel,
    DateTimeOffset UpdatedAt);

/// <summary>Headline numbers of a service page.</summary>
/// <param name="ProviderCount">Providers listing the service.</param>
/// <param name="PricedCount">Of those, providers with a published price in the page's unit.</param>
/// <param name="DataDate">UTC date of the latest change among the providers; null without providers.</param>
public sealed record ServiceStats(int ProviderCount, int PricedCount, int? MinPriceUsd, int? MedianPriceUsd, int? MaxPriceUsd, DateOnly? DataDate)
{
    /// <summary>Count, price range and median (<see cref="SiteData.Median"/>), and data date of the rows. Pure, no I/O.</summary>
    public static ServiceStats From(IReadOnlyCollection<ServiceProviderRow> providers)
    {
        ArgumentNullException.ThrowIfNull(providers);
        var prices = providers.Where(p => p.PriceUsd is not null).Select(p => p.PriceUsd!.Value).ToList();
        return new ServiceStats(
            providers.Count,
            prices.Count,
            prices.Count == 0 ? null : prices.Min(),
            SiteData.Median(prices),
            prices.Count == 0 ? null : prices.Max(),
            providers.Count == 0 ? null : Display.UtcDate(providers.Max(p => p.UpdatedAt)));
    }
}

/// <summary>Everything a service page shows: providers in the order set by the editors (see <see cref="GetServiceQuery"/>).</summary>
/// <param name="IndexableProviderCount">Of <paramref name="Providers"/>, those whose own page is indexable (<see cref="SiteData.IsIndexable"/>);
/// decides the thin-page guard, while the page lists all of them.</param>
public sealed record ServiceDetails(ServicePage Page, IReadOnlyList<ServiceProviderRow> Providers, ServiceStats Stats, int IndexableProviderCount)
{
    public bool IsIndexable => ServicePages.IsIndexable(IndexableProviderCount);
}
