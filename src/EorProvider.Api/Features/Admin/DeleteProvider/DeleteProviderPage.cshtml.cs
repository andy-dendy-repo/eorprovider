using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;

namespace EorProvider.Api.Features.Admin.DeleteProvider;

/// <summary>
/// <c>/{Admin:Path}/providers/{id}/delete</c>: GET shows what will be removed, POST deletes the provider permanently through
/// <see cref="DeleteProviderHandler"/> and redirects to the admin list (<c>?deleted={name}</c>).
/// </summary>
public sealed class DeleteProviderPageModel(AppDbContext db, IOutputCacheStore outputCache, AdminSettings admin) : PageModel
{
    public DeleteSummary Provider { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(int id, CancellationToken cancellationToken)
    {
        var result = await DeleteProviderHandler.GetAsync(db, id, cancellationToken);
        if (!result.IsOk)
        {
            return NotFound();
        }

        Provider = result.Value!;
        ViewData["Title"] = $"Delete {Provider.Name}";
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id, CancellationToken cancellationToken)
    {
        var result = await DeleteProviderHandler.DeleteAsync(db, outputCache, id, cancellationToken);
        return result.IsOk
            ? LocalRedirect(admin.Url() + "?deleted=" + Uri.EscapeDataString(result.Value!.Name))
            : NotFound();
    }
}
