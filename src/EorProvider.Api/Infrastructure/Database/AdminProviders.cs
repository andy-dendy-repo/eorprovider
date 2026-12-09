using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Infrastructure.Database;

/// <summary>
/// Provider access for the admin pages and the admin API: hidden providers included (the <see cref="AppDbContext.VisibleFilter"/>
/// query filter ignored), and the bookkeeping every admin write ends with.
/// </summary>
public static class AdminProviders
{
    /// <summary>Every provider, hidden ones included.</summary>
    public static IQueryable<Provider> All(AppDbContext db)
    {
        ArgumentNullException.ThrowIfNull(db);
        return db.Providers.IgnoreQueryFilters();
    }

    /// <summary>Whether a provider (visible or hidden) with this id exists.</summary>
    public static Task<bool> ExistsAsync(AppDbContext db, int id, CancellationToken cancellationToken) =>
        All(db).AnyAsync(p => p.Id == id, cancellationToken);

    /// <summary>
    /// After a write to a provider or one of its facts: sets its <see cref="Provider.UpdatedAt"/> to <paramref name="now"/> and
    /// evicts the public pages from the output cache, so they show the change now.
    /// </summary>
    public static async Task ChangedAsync(
        AppDbContext db, IOutputCacheStore outputCache, int id, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(outputCache);
        await All(db).Where(p => p.Id == id).ExecuteUpdateAsync(set => set.SetProperty(p => p.UpdatedAt, now), cancellationToken);
        await outputCache.EvictByTagAsync(SiteCache.ProvidersTag, cancellationToken);
    }
}
