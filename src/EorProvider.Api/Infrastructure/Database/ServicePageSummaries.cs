using EorProvider.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Infrastructure.Database;

/// <summary>Provider count, lowest published price and last data change of one service page (sitemap, llms.txt).</summary>
/// <param name="LastUpdated">UTC date of the latest change among its providers; null without providers.</param>
/// <param name="IndexableProviderCount">Of <paramref name="ProviderCount"/>, providers whose own page is indexable (<see cref="Provider.IsIndexable"/>).</param>
public sealed record ServicePageSummary(ServicePage Page, int ProviderCount, int? MinPriceUsd, DateOnly? LastUpdated, int IndexableProviderCount)
{
    /// <summary>Enough providers with an indexable page to be indexed (see <see cref="ServicePages.MinIndexableProviders"/>).</summary>
    public bool IsIndexable => ServicePages.IsIndexable(IndexableProviderCount);
}

/// <summary>Loads one <see cref="ServicePageSummary"/> per service page with the rules in <see cref="ServicePages"/> and <see cref="PriceRules"/>.</summary>
public static class ServicePageSummaries
{
    /// <summary>One summary per service page, in <see cref="ServicePages.All"/> order. DateTimeOffset cannot be aggregated in SQLite: reduced in memory.</summary>
    public static async Task<IReadOnlyList<ServicePageSummary>> LoadAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        var summaries = new List<ServicePageSummary>(ServicePages.All.Count);
        foreach (var page in ServicePages.All)
        {
            var providers = await db.Providers.AsNoTracking()
                .Where(ServicePages.Offering(page))
                .Select(p => new { p.Id, p.BasePriceUsd, p.CountriesCovered, p.UpdatedAt })
                .ToListAsync(cancellationToken);
            var indexable = providers.Count(p => Provider.IsIndexable(p.BasePriceUsd, p.CountriesCovered));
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
                .Where(ServicePages.ComparablePrice(page))
                .Select(f => new { f.AmountUsdMinor, f.AmountMinor, f.Currency })
                .ToListAsync(cancellationToken);

            var minUsdMinor = prices.Select(f => PriceRules.UsdMinor(f.AmountUsdMinor, f.AmountMinor, f.Currency)).Min();
            summaries.Add(new ServicePageSummary(
                page,
                providers.Count,
                minUsdMinor is { } minor ? PriceRules.WholeUsd(minor) : null,
                providers.Count == 0 ? null : DateOnly.FromDateTime(providers.Max(p => p.UpdatedAt).UtcDateTime),
                indexable));
        }

        return summaries;
    }
}
