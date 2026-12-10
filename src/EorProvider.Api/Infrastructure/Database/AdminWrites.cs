using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Infrastructure.Database;

/// <summary>
/// The one write path of the admin handlers. Admin queries see every provider, hidden ones included
/// (<c>IgnoreQueryFilters</c>); a successful change sets <see cref="Provider.UpdatedAt"/>, saves and evicts the cached public
/// pages, so they show the change at once.
/// </summary>
public static class AdminWrites
{
    /// <summary>The tracked provider (hidden ones too), or null.</summary>
    public static Task<Provider?> FindProviderAsync(AppDbContext db, int providerId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        return db.Providers.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.Id == providerId, cancellationToken);
    }

    /// <summary>Sets <see cref="Provider.UpdatedAt"/> to now, saves all tracked changes and evicts the public pages.</summary>
    public static async Task SaveAsync(
        AppDbContext db, Provider provider, IOutputCacheStore outputCache, TimeProvider clock, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(clock);
        provider.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(cancellationToken);
        await EvictAsync(outputCache, cancellationToken);
    }

    /// <summary>Evicts every cached response built from provider data (<see cref="SiteCache.ProvidersTag"/>).</summary>
    public static async Task EvictAsync(IOutputCacheStore outputCache, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(outputCache);
        await outputCache.EvictByTagAsync(SiteCache.ProvidersTag, cancellationToken);
    }

    /// <summary>Whether <paramref name="code"/> (upper-case alpha-2) is in the seeded Countries table.</summary>
    public static Task<bool> CountryExistsAsync(AppDbContext db, string code, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        return db.Countries.AnyAsync(c => c.Code == code, cancellationToken);
    }

    /// <summary>Header and tab bar model of the provider admin pages; null when the provider does not exist.</summary>
    public static Task<ProviderAdminHeader?> HeaderAsync(AppDbContext db, int providerId, string activeTab, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        return db.Providers.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.Id == providerId)
            .Select(p => new ProviderAdminHeader(p.Id, p.Name, p.Slug, p.IsVisible, activeTab))
            .FirstOrDefaultAsync(cancellationToken);
    }
}
