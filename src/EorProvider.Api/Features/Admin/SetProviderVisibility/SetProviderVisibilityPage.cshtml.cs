using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;

namespace EorProvider.Api.Features.Admin.SetProviderVisibility;

/// <summary>
/// POST <c>/{Admin:Path}/providers/{id}/visibility</c> (form fields <c>isVisible</c>, <c>returnUrl</c>; antiforgery): the
/// Hide/Show buttons of the admin list and edit page. Redirects to <c>returnUrl</c> when it is an admin URL, else to the edit
/// page. GET is 404.
/// </summary>
public sealed class SetProviderVisibilityPageModel(
    AppDbContext db, IOutputCacheStore outputCache, TimeProvider clock, AdminSettings admin) : PageModel
{
    public IActionResult OnGet() => NotFound();

    public async Task<IActionResult> OnPostAsync(int id, bool isVisible, string? returnUrl, CancellationToken cancellationToken)
    {
        if (!await SetProviderVisibilityHandler.HandleAsync(db, outputCache, id, isVisible, clock.GetUtcNow(), cancellationToken))
        {
            return NotFound();
        }

        return LocalRedirect(Url.IsLocalUrl(returnUrl) && admin.IsAdminUrl(returnUrl) ? returnUrl! : admin.Url($"providers/{id}"));
    }
}
