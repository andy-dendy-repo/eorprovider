using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;

namespace EorProvider.Api.Features.Admin.ProviderVisibility;

/// <summary>
/// <c>/{Admin:Path}/providers/{id}/visibility</c>: target of the Show/Hide buttons (admin list and provider header). POST sets
/// the visibility through <see cref="ProviderVisibilityHandler"/> and redirects to <c>returnUrl</c> when it is an admin URL (else
/// the admin home) with a notice. GET redirects to the provider's Core tab.
/// </summary>
public sealed class ProviderVisibilityPageModel(AppDbContext db, IOutputCacheStore outputCache, TimeProvider clock, AdminSettings admin)
    : PageModel
{
    [BindProperty]
    public VisibilityInput Input { get; set; } = new();

    [BindProperty(Name = "returnUrl")]
    public string? ReturnUrl { get; set; }

    public IActionResult OnGet(int id) => LocalRedirect(admin.Url(ProviderAdminTabs.Url(id, ProviderAdminTabs.Core)));

    public async Task<IActionResult> OnPostAsync(int id, CancellationToken cancellationToken)
    {
        var result = ModelState.IsValid
            ? await ProviderVisibilityHandler.SetAsync(db, outputCache, clock, id, Input, cancellationToken)
            : AdminResult.Invalid<ProviderVisibilityResult>("isVisible", "Required: true or false.");
        switch (result.Outcome)
        {
            case AdminOutcome.NotFound:
                return NotFound();
            case AdminOutcome.Invalid:
                result.CopyErrorsTo(ModelState);
                Response.StatusCode = StatusCodes.Status400BadRequest;
                ViewData["Title"] = "Visibility";
                return Page();
            default:
                var target = Url.IsLocalUrl(ReturnUrl) && admin.IsAdminUrl(ReturnUrl) ? ReturnUrl! : admin.Url();
                var separator = target.Contains('?', StringComparison.Ordinal) ? '&' : '?';
                return LocalRedirect($"{target}{separator}notice={(result.Value!.IsVisible ? "shown" : "hidden")}");
        }
    }
}
