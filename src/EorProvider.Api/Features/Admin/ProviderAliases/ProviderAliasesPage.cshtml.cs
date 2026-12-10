using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;

namespace EorProvider.Api.Features.Admin.ProviderAliases;

/// <summary>
/// Aliases tab <c>/{Admin:Path}/providers/{id}/aliases</c>: the aliases, an add form (<c>?handler=add</c>) and a delete button per
/// row (<c>?handler=delete&amp;aliasId=</c>), all through <see cref="ProviderAliasesHandler"/>. Writes redirect back with a
/// notice; invalid input answers 400 with the form.
/// </summary>
public sealed class ProviderAliasesPageModel(AppDbContext db, IOutputCacheStore outputCache, TimeProvider clock, AdminSettings admin)
    : PageModel
{
    [BindProperty]
    public AliasInput Input { get; set; } = new();

    public ProviderAdminHeader Header { get; private set; } = null!;

    public IReadOnlyList<AliasRow> Rows { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(int id, CancellationToken cancellationToken) =>
        await LoadAsync(id, cancellationToken) ? Page() : NotFound();

    public async Task<IActionResult> OnPostAddAsync(int id, CancellationToken cancellationToken)
    {
        var result = await ProviderAliasesHandler.AddAsync(db, outputCache, clock, id, Input, cancellationToken);
        switch (result.Outcome)
        {
            case AdminOutcome.NotFound:
                return NotFound();
            case AdminOutcome.Invalid:
                result.CopyErrorsTo(ModelState);
                if (!await LoadAsync(id, cancellationToken))
                {
                    return NotFound();
                }

                Response.StatusCode = StatusCodes.Status400BadRequest;
                return Page();
            default:
                return TabRedirect(id, "added");
        }
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id, int aliasId, CancellationToken cancellationToken)
    {
        var result = await ProviderAliasesHandler.DeleteAsync(db, outputCache, clock, id, aliasId, cancellationToken);
        return result.IsOk ? TabRedirect(id, "deleted") : NotFound();
    }

    private LocalRedirectResult TabRedirect(int id, string notice) =>
        LocalRedirect(admin.Url(ProviderAdminTabs.Url(id, ProviderAdminTabs.Aliases)) + "?notice=" + notice);

    private async Task<bool> LoadAsync(int id, CancellationToken cancellationToken)
    {
        var header = await AdminWrites.HeaderAsync(db, id, ProviderAdminTabs.Aliases, cancellationToken);
        var rows = await ProviderAliasesHandler.ListAsync(db, id, cancellationToken);
        if (header is null || !rows.IsOk)
        {
            return false;
        }

        Header = header;
        Rows = rows.Value!;
        ViewData["Title"] = $"Aliases of {header.Name}";
        return true;
    }
}
