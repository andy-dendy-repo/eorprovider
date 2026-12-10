using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;

namespace EorProvider.Api.Features.Admin.ProviderTerms;

/// <summary>
/// Terms tab <c>/{Admin:Path}/providers/{id}/terms</c>: the term rows, an add-or-save form (<c>?handler=upsert</c>, prefilled by
/// <c>?edit={kind}</c>) and a delete button per row (<c>?handler=delete&amp;kind=</c>), all through
/// <see cref="ProviderTermsHandler"/>. Writes redirect back with a notice; invalid input answers 400 with the form.
/// </summary>
public sealed class ProviderTermsPageModel(AppDbContext db, IOutputCacheStore outputCache, TimeProvider clock, AdminSettings admin)
    : PageModel
{
    public static IReadOnlyList<string> KindOptions { get; } = Enum.GetNames<TermKind>();
    public static IReadOnlyList<string> StatusOptions { get; } = Enum.GetNames<TermStatus>();

    [BindProperty]
    public TermInput Input { get; set; } = new();

    /// <summary>The term kind of the form (posted as <c>kind</c>).</summary>
    [BindProperty(Name = "kind")]
    public string? Kind { get; set; }

    public ProviderAdminHeader Header { get; private set; } = null!;

    public IReadOnlyList<TermRow> Rows { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(int id, string? edit, CancellationToken cancellationToken)
    {
        if (!await LoadAsync(id, cancellationToken))
        {
            return NotFound();
        }

        if (Rows.FirstOrDefault(r => string.Equals(r.Kind, edit, StringComparison.OrdinalIgnoreCase)) is { } row)
        {
            Kind = row.Kind;
            Input = new TermInput { Status = row.Status, Text = row.Text, SourceUrl = row.SourceUrl, VerifiedOn = row.VerifiedOn };
        }

        return Page();
    }

    public async Task<IActionResult> OnPostUpsertAsync(int id, CancellationToken cancellationToken)
    {
        var result = ModelState.IsValid
            ? await ProviderTermsHandler.UpsertAsync(db, outputCache, clock, id, Kind, Input, cancellationToken)
            : null;
        if (result?.Outcome == AdminOutcome.NotFound)
        {
            return NotFound();
        }

        if (result is null || result.Outcome == AdminOutcome.Invalid)
        {
            result?.CopyErrorsTo(ModelState);
            if (!await LoadAsync(id, cancellationToken))
            {
                return NotFound();
            }

            Response.StatusCode = StatusCodes.Status400BadRequest;
            return Page();
        }

        return TabRedirect(id, "saved");
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id, CancellationToken cancellationToken)
    {
        var result = await ProviderTermsHandler.DeleteAsync(db, outputCache, clock, id, Kind, cancellationToken);
        return result.IsOk ? TabRedirect(id, "deleted") : NotFound();
    }

    private LocalRedirectResult TabRedirect(int id, string notice) =>
        LocalRedirect(admin.Url(ProviderAdminTabs.Url(id, ProviderAdminTabs.Terms)) + "?notice=" + notice);

    private async Task<bool> LoadAsync(int id, CancellationToken cancellationToken)
    {
        var header = await AdminWrites.HeaderAsync(db, id, ProviderAdminTabs.Terms, cancellationToken);
        var rows = await ProviderTermsHandler.ListAsync(db, id, cancellationToken);
        if (header is null || !rows.IsOk)
        {
            return false;
        }

        Header = header;
        Rows = rows.Value!;
        ViewData["Title"] = $"Terms of {header.Name}";
        return true;
    }
}
