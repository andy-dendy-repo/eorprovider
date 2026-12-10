using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Services.GetService;

/// <summary>
/// Loads the providers of one service page and their price (rules in <see cref="ServicePages"/>, shared with the sitemap and
/// llms.txt): on the EOR page <see cref="Domain.Provider.BasePriceUsd"/> with the as-stated text of the price row it matches,
/// elsewhere the lowest comparable published price. Providers come in the public list order (<see cref="Domain.Provider.SortOrder"/>
/// set by the editors, null last, then name, then id; same as the listing), applied in SQL. Two AsNoTracking projections; the
/// lowest price per provider and dates are reduced in memory (SQLite cannot order DateTimeOffset).
/// </summary>
public static class GetServiceQuery
{
    public static async Task<ServiceDetails> HandleAsync(AppDbContext db, ServicePage page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(page);

        var providers = await db.Providers.AsNoTracking()
            .Where(ServicePages.Offering(page))
            .OrderBy(p => p.SortOrder == null)
            .ThenBy(p => p.SortOrder)
            .ThenBy(p => p.Name)
            .ThenBy(p => p.Id)
            .Select(p => new { p.Id, Slug = p.Slug!, p.Name, p.CountriesCovered, p.EntityModel, p.UpdatedAt, p.BasePriceUsd })
            .ToListAsync(cancellationToken);

        var ids = providers.ConvertAll(p => p.Id);
        var lowest = (await db.ProviderPrices.AsNoTracking()
                .Where(f => ids.Contains(f.ProviderId))
                .Where(ServicePages.ComparablePrice(page))
                .Select(f => new { f.ProviderId, f.AmountUsdMinor, f.AmountMinor, f.Currency, f.AsStated, f.VerifiedOn })
                .ToListAsync(cancellationToken))
            .Select(f => new { f.ProviderId, UsdMinor = ServicePages.UsdMinor(f.AmountUsdMinor, f.AmountMinor, f.Currency)!.Value, f.AsStated, f.VerifiedOn })
            .GroupBy(f => f.ProviderId)
            .ToDictionary(g => g.Key, g => g.OrderBy(f => f.UsdMinor).ThenBy(f => f.AsStated, StringComparer.Ordinal).First());

        var rows = providers
            .Select(p =>
            {
                var price = lowest.GetValueOrDefault(p.Id);
                var priceUsd = price is null ? (int?)null : ServicePages.WholeUsd(price.UsdMinor);
                if (page.UsesBasePrice)
                {
                    // Same number as the listing; the row's text and date only when the row is that number.
                    if (priceUsd != p.BasePriceUsd)
                    {
                        price = null;
                    }

                    priceUsd = p.BasePriceUsd;
                }

                return new ServiceProviderRow(
                    p.Slug,
                    p.Name,
                    priceUsd,
                    price?.AsStated,
                    price?.VerifiedOn,
                    p.CountriesCovered,
                    p.EntityModel,
                    p.UpdatedAt);
            })
            .ToList();

        var indexable = providers.Count(p => SiteData.IsIndexable(p.BasePriceUsd, p.CountriesCovered));
        return new ServiceDetails(page, rows, ServiceStats.From(rows), indexable);
    }
}
