using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Infrastructure.Database;

/// <summary>Headline numbers shown on the listing page and in llms.txt.</summary>
/// <param name="ProviderCount">All listed providers.</param>
/// <param name="PricedCount">Providers with a published "EOR from" price.</param>
/// <param name="LastUpdated">UTC date of the most recent provider change; null when there are no providers.</param>
public sealed record SiteStats(
    int ProviderCount, int PricedCount, int? MedianPriceUsd, int? MinPriceUsd, int? MaxPriceUsd, DateOnly? LastUpdated);

/// <summary>Loads <see cref="SiteStats"/>, shared by the listing and llms.txt so they agree on the same numbers.</summary>
public static class SiteStatsQuery
{
    /// <summary>Count, price median/range and last update. SQLite cannot aggregate DateTimeOffset, so values are reduced in memory.</summary>
    public static async Task<SiteStats> LoadAsync(AppDbContext db, CancellationToken cancellationToken)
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
            PriceRules.Median(prices),
            prices.Count == 0 ? null : prices.Min(),
            prices.Count == 0 ? null : prices.Max(),
            lastUpdated);
    }
}
