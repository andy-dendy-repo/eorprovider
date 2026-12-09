using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Admin.DeleteProvider;

/// <summary>
/// Deletes a provider (visible or hidden) permanently, shared by the delete page and <c>DELETE /api/admin/providers/{id}</c>.
/// Its facts and aliases cascade; source items are unlinked (FK set null), so a later import of the same page can recreate it.
/// Evicts the public pages from the output cache.
/// </summary>
public static class DeleteProviderHandler
{
    /// <summary>The deleted provider's name, or null when no provider has this id.</summary>
    public static async Task<string?> HandleAsync(
        AppDbContext db, IOutputCacheStore outputCache, int id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(outputCache);
        var name = await AdminProviders.All(db).AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => p.Name)
            .FirstOrDefaultAsync(cancellationToken);
        if (name is null)
        {
            return null;
        }

        // One DELETE; the database cascades facts and aliases and sets SourceItems.ProviderId to null.
        await AdminProviders.All(db).Where(p => p.Id == id).ExecuteDeleteAsync(cancellationToken);
        await outputCache.EvictByTagAsync(SiteCache.ProvidersTag, cancellationToken); // public pages drop it now
        return name;
    }
}
