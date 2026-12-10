using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;

namespace EorProvider.Api.Features.Admin.ProviderServices;

/// <summary>
/// Services tab <c>/{Admin:Path}/providers/{id}/services</c>: one checkbox per service; Save replaces the set through
/// <see cref="ProviderServicesHandler"/> and redirects back with a notice. Invalid input answers 400 with the form.
/// </summary>
public sealed class ProviderServicesPageModel(AppDbContext db, IOutputCacheStore outputCache, TimeProvider clock, AdminSettings admin)
    : PageModel
{
    [BindProperty]
    public ServicesInput Input { get; set; } = new();

    public ProviderAdminHeader Header { get; private set; } = null!;

    public IReadOnlyList<ServiceChoice> Choices { get; private set; } = [];

    /// <summary>Checked slugs: the stored set, or the posted one after a failed save.</summary>
    public IReadOnlyList<string> Checked { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(int id, CancellationToken cancellationToken)
    {
        var stored = await ProviderServicesHandler.GetAsync(db, id, cancellationToken);
        if (!stored.IsOk || !await LoadAsync(id, cancellationToken))
        {
            return NotFound();
        }

        Checked = stored.Value!.Services;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id, CancellationToken cancellationToken)
    {
        Input.Services ??= []; // no box checked: nothing is posted
        var result = await ProviderServicesHandler.SetAsync(db, outputCache, clock, id, Input, cancellationToken);
        if (result.Outcome == AdminOutcome.NotFound || !await LoadAsync(id, cancellationToken))
        {
            return NotFound();
        }

        if (result.Outcome == AdminOutcome.Invalid)
        {
            result.CopyErrorsTo(ModelState);
            Checked = Input.Services;
            Response.StatusCode = StatusCodes.Status400BadRequest;
            return Page();
        }

        return LocalRedirect(admin.Url(ProviderAdminTabs.Url(id, ProviderAdminTabs.Services)) + "?notice=saved");
    }

    private async Task<bool> LoadAsync(int id, CancellationToken cancellationToken)
    {
        var header = await AdminWrites.HeaderAsync(db, id, ProviderAdminTabs.Services, cancellationToken);
        if (header is null)
        {
            return false;
        }

        Header = header;
        Choices = await ProviderServicesHandler.ChoicesAsync(db, cancellationToken);
        ViewData["Title"] = $"Services of {header.Name}";
        return true;
    }
}
