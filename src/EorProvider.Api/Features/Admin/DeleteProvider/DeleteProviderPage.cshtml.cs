using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Admin.DeleteProvider;

/// <summary>
/// <c>/{Admin:Path}/providers/{id}/delete</c>: GET shows what will be removed, POST deletes the provider permanently with
/// <see cref="DeleteProviderHandler"/> (shared with the API) and redirects to the admin list (<c>?deleted={name}</c>).
/// </summary>
public sealed class DeleteProviderPageModel(AppDbContext db, IOutputCacheStore outputCache, AdminSettings admin) : PageModel
{
    public DeleteSummary Provider { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(int id, CancellationToken cancellationToken)
    {
        var provider = await AdminProviders.All(db).AsNoTracking()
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
        var name = await DeleteProviderHandler.HandleAsync(db, outputCache, id, cancellationToken);
        if (name is null)
        {
            return NotFound();
        }

        return LocalRedirect(admin.Url() + "?deleted=" + Uri.EscapeDataString(name));
    }
}

/// <summary>The provider to delete and how many rows go with it.</summary>
public sealed record DeleteSummary(
    int Id, string Name, string? Slug, int Prices, int Terms, int Countries, int Ratings, int Aliases, int SourceItems);
