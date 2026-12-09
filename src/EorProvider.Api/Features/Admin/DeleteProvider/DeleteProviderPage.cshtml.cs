using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Admin.DeleteProvider;

/// <summary>
/// <c>/{Admin:Path}/providers/{id}/delete</c>: GET shows what will be removed, POST deletes the provider permanently. Its facts
/// and aliases cascade; source items are unlinked (FK set null), so a later import of the same page can recreate it. Evicts the
/// public pages from the output cache and redirects to the admin list (<c>?deleted={name}</c>).
/// </summary>
public sealed class DeleteProviderPageModel(AppDbContext db, IOutputCacheStore outputCache, AdminSettings admin) : PageModel
{
    public DeleteSummary Provider { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(int id, CancellationToken cancellationToken)
    {
        var provider = await db.Providers.AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new DeleteSummary(
                p.Id,
                p.Name,
                p.Slug,
                p.Prices.Count,
                p.Terms.Count,
                p.Countries.Count,
                p.Ratings.Count,
                p.Aliases.Count,
                db.SourceItems.Count(i => i.ProviderId == p.Id)))
            .FirstOrDefaultAsync(cancellationToken);
        if (provider is null)
        {
            return NotFound();
        }

        Provider = provider;
        ViewData["Title"] = $"Delete {provider.Name}";
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id, CancellationToken cancellationToken)
    {
        var name = await db.Providers.AsNoTracking().Where(p => p.Id == id).Select(p => p.Name).FirstOrDefaultAsync(cancellationToken);
        if (name is null)
        {
            return NotFound();
        }

        // One DELETE; the database cascades facts and aliases and sets SourceItems.ProviderId to null.
        await db.Providers.Where(p => p.Id == id).ExecuteDeleteAsync(cancellationToken);
        await outputCache.EvictByTagAsync(SiteCache.ProvidersTag, cancellationToken); // public pages drop it now

        return LocalRedirect(admin.Url() + "?deleted=" + Uri.EscapeDataString(name));
    }
}

/// <summary>The provider to delete and how many rows go with it.</summary>
public sealed record DeleteSummary(
    int Id, string Name, string? Slug, int Prices, int Terms, int Countries, int Ratings, int Aliases, int SourceItems);
