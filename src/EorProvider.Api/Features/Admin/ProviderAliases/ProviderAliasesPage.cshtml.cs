using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Admin.ProviderAliases;

/// <summary>
/// <c>/{Admin:Path}/providers/{id}/aliases</c>: the provider's aliases with Delete and a form that adds one. Writes go through
/// <see cref="ProviderAliasesHandler"/> (shared with the admin API); invalid or taken aliases answer 400 with the errors.
/// </summary>
public sealed class ProviderAliasesPageModel(AppDbContext db, IOutputCacheStore outputCache, TimeProvider clock, AdminSettings admin)
    : PageModel
{
    [BindProperty]
    public ProviderAliasRequest Form { get; set; } = new();

    /// <summary>Notice of the previous write.</summary>
    [BindProperty(SupportsGet = true, Name = "done")]
    public string? Done { get; set; }

    public int ProviderId { get; private set; }

    public string ProviderName { get; private set; } = string.Empty;

    public IReadOnlyList<ProviderAliasRow> Rows { get; private set; } = [];

    public IReadOnlyList<string> Errors { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(int id, CancellationToken cancellationToken) =>
        await LoadAsync(id, cancellationToken) ? Page() : NotFound();

    public async Task<IActionResult> OnPostAsync(int id, CancellationToken cancellationToken)
    {
        if (ModelState.IsValid)
        {
            var result = await ProviderAliasesHandler.AddAsync(db, outputCache, id, Form, clock.GetUtcNow(), cancellationToken);
            if (result.Status == WriteStatus.NotFound)
            {
                return NotFound();
            }

            if (result.Succeeded)
            {
                return LocalRedirect(PageUrl(id, "Added " + result.Value!.Alias));
            }

            Errors = result.Errors.SelectMany(e => e.Value.Select(m => $"{e.Key}: {m}")).ToList();
        }
        else
        {
            Errors = ModelState.Where(e => e.Value is not null).SelectMany(e => e.Value!.Errors.Select(m => $"{e.Key}: {m.ErrorMessage}")).ToList();
        }

        if (!await LoadAsync(id, cancellationToken))
        {
            return NotFound();
        }

        Response.StatusCode = StatusCodes.Status400BadRequest;
        return Page();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id, int aliasId, CancellationToken cancellationToken) =>
        await ProviderAliasesHandler.DeleteAsync(db, outputCache, id, aliasId, clock.GetUtcNow(), cancellationToken)
            ? LocalRedirect(PageUrl(id, "Deleted an alias"))
            : NotFound();

    private string PageUrl(int id, string done) => admin.Url($"providers/{id}/aliases") + "?done=" + Uri.EscapeDataString(done);

    private async Task<bool> LoadAsync(int id, CancellationToken cancellationToken)
    {
        var name = await AdminProviders.All(db).AsNoTracking().Where(p => p.Id == id).Select(p => p.Name).FirstOrDefaultAsync(cancellationToken);
        if (name is null)
        {
            return false;
        }

        ProviderId = id;
        ProviderName = name;
        Rows = await ProviderAliasesHandler.ListAsync(db, id, cancellationToken);
        ViewData["Title"] = $"{name}: aliases";
        return true;
    }
}
