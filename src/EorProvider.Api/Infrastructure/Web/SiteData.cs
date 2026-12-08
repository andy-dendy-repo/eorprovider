using System.Linq.Expressions;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Database.Entities;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Infrastructure.Web;

/// <summary>Headline numbers shown on the listing page and in llms.txt.</summary>
/// <param name="ProviderCount">All listed providers.</param>
/// <param name="PricedCount">Providers with a published "EOR from" price.</param>
/// <param name="LastUpdated">UTC date of the most recent provider change; null when there are no providers.</param>
public sealed record SiteStats(
    int ProviderCount, int PricedCount, int? MedianPriceUsd, int? MinPriceUsd, int? MaxPriceUsd, DateOnly? LastUpdated);

/// <summary>
/// Site-wide read model shared by pages and SEO endpoints, so the listing, llms.txt and sitemap agree on the same numbers
/// and on which provider pages are indexable.
/// </summary>
public static class SiteData
{
    /// <summary>A provider page with a slug and at least a price or a country count (otherwise it is thin and <c>noindex</c>).</summary>
    public static Expression<Func<Provider, bool>> Indexable { get; } =
        p => p.Slug != null && (p.BasePriceUsd != null || p.CountriesCovered != null);

    /// <summary>Same rule as <see cref="Indexable"/> for a loaded provider.</summary>
    public static bool IsIndexable(int? basePriceUsd, int? countriesCovered) =>
        basePriceUsd is not null || countriesCovered is not null;

    /// <summary>Count, price median/range and last update. SQLite cannot aggregate DateTimeOffset, so values are reduced in memory.</summary>
    public static async Task<SiteStats> LoadStatsAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        var rows = await db.Providers.AsNoTracking()
            .Select(p => new { p.BasePriceUsd, p.UpdatedAt })
            .ToListAsync(cancellationToken);

        var prices = rows.Where(r => r.BasePriceUsd is not null).Select(r => r.BasePriceUsd!.Value).ToList();
        DateOnly? lastUpdated = rows.Count == 0 ? null : Display.UtcDate(rows.Max(r => r.UpdatedAt));
        return new SiteStats(
            rows.Count,
            prices.Count,
            Median(prices),
            prices.Count == 0 ? null : prices.Min(),
            prices.Count == 0 ? null : prices.Max(),
            lastUpdated);
    }

    /// <summary>Median rounded to whole dollars (midpoint away from zero); null for an empty list.</summary>
    public static int? Median(IReadOnlyCollection<int> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count == 0)
        {
            return null;
        }

        var sorted = values.Order().ToArray();
        var middle = sorted.Length / 2;
        return sorted.Length % 2 == 1
            ? sorted[middle]
            : (int)Math.Round(((long)sorted[middle - 1] + sorted[middle]) / 2m, MidpointRounding.AwayFromZero);
    }
}
