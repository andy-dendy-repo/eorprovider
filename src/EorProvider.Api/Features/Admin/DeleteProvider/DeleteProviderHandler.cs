using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Admin.DeleteProvider;

/// <summary>
/// Deletes a provider permanently (hidden ones too). Its facts, aliases and services cascade; source items are unlinked (FK
/// set null), so a later import of the same page can recreate it. Evicts the public pages.
/// </summary>
public static class DeleteProviderHandler
{
    /// <summary>What a delete would remove.</summary>
    public static async Task<AdminResult<DeleteSummary>> GetAsync(AppDbContext db, int id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        var summary = await db.Providers.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new DeleteSummary(
                p.Id,
                p.Name,
                p.Slug,
                db.ProviderPrices.IgnoreQueryFilters().Count(f => f.ProviderId == p.Id),
                db.ProviderTerms.IgnoreQueryFilters().Count(f => f.ProviderId == p.Id),
                db.ProviderCountries.IgnoreQueryFilters().Count(f => f.ProviderId == p.Id),
                db.ProviderRatings.IgnoreQueryFilters().Count(f => f.ProviderId == p.Id),
                db.ProviderAliases.IgnoreQueryFilters().Count(a => a.ProviderId == p.Id),
                db.SourceItems.Count(i => i.ProviderId == p.Id)))
            .FirstOrDefaultAsync(cancellationToken);
        return summary is null ? AdminResult.NotFound<DeleteSummary>() : AdminResult.Ok(summary);
    }

    public static async Task<AdminResult<DeletedProvider>> DeleteAsync(
        AppDbContext db, IOutputCacheStore outputCache, int id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        var name = await db.Providers.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => p.Name)
            .FirstOrDefaultAsync(cancellationToken);
        if (name is null)
        {
            return AdminResult.NotFound<DeletedProvider>();
        }

        // One DELETE; the database cascades facts, aliases and services and sets SourceItems.ProviderId to null.
        await db.Providers.IgnoreQueryFilters().Where(p => p.Id == id).ExecuteDeleteAsync(cancellationToken);
        await AdminWrites.EvictAsync(outputCache, cancellationToken); // public pages drop it now
        return AdminResult.Ok(new DeletedProvider(id, name));
    }
}

/// <summary>The provider to delete and how many rows go with it.</summary>
public sealed record DeleteSummary(
    int Id, string Name, string? Slug, int Prices, int Terms, int Countries, int Ratings, int Aliases, int SourceItems);

/// <summary>The deleted provider.</summary>
public sealed record DeletedProvider(int Id, string Name);
