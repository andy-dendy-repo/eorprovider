using EorProvider.Api.Infrastructure.Database;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Admin.SetProviderVisibility;

/// <summary>
/// Shows or hides a provider on the public site (pages, API, MCP, SEO files). Shared by the Hide/Show buttons and
/// <c>PATCH /api/admin/providers/{id}/visibility</c>. Sets <c>UpdatedAt</c> and evicts the public pages from the output cache.
/// </summary>
public static class SetProviderVisibilityHandler
{
    /// <summary>False when no provider has this id.</summary>
    public static async Task<bool> HandleAsync(
        AppDbContext db, IOutputCacheStore outputCache, int id, bool isVisible, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var updated = await AdminProviders.All(db)
            .Where(p => p.Id == id)
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.IsVisible, isVisible), cancellationToken);
        if (updated == 0)
        {
            return false;
        }

        await AdminProviders.ChangedAsync(db, outputCache, id, now, cancellationToken);
        return true;
    }
}

/// <summary>Body of <c>PATCH /api/admin/providers/{id}/visibility</c>.</summary>
public sealed record SetProviderVisibilityRequest(bool? IsVisible);
