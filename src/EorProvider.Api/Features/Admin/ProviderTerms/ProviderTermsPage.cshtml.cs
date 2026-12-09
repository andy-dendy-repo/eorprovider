using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Admin.ProviderTerms;

/// <summary>
/// <c>/{Admin:Path}/providers/{id}/terms</c>: the provider's terms with Edit (<c>?edit={kind}</c> prefills the form) and Delete,
/// and a form that adds or replaces one term. Writes go through <see cref="ProviderTermsHandler"/> (shared with the admin API);
/// invalid input answers 400 with the errors.
/// </summary>
public sealed class ProviderTermsPageModel(AppDbContext db, IOutputCacheStore outputCache, TimeProvider clock, AdminSettings admin)
    : PageModel
{
    public static IReadOnlyList<string> KindOptions { get; } = ApiEnums.Names<TermKind>();

    public static IReadOnlyList<string> StatusOptions { get; } = ApiEnums.Names<TermStatus>();

    [BindProperty]
    public ProviderTermRequest Form { get; set; } = new();

    /// <summary>Term kind of the form (kebab-case).</summary>
    [BindProperty]
    public string? Kind { get; set; }

    /// <summary>Kind whose row prefills the form.</summary>
    [BindProperty(SupportsGet = true, Name = "edit")]
    public string? Edit { get; set; }

    /// <summary>Notice of the previous write.</summary>
    [BindProperty(SupportsGet = true, Name = "done")]
    public string? Done { get; set; }

    public int ProviderId { get; private set; }

    public string ProviderName { get; private set; } = string.Empty;

    public IReadOnlyList<ProviderTermRow> Rows { get; private set; } = [];

    public IReadOnlyList<string> Errors { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(int id, CancellationToken cancellationToken)
    {
        if (!await LoadAsync(id, cancellationToken))
        {
            return NotFound();
        }

        if (Rows.FirstOrDefault(r => string.Equals(r.Kind, Edit, StringComparison.OrdinalIgnoreCase)) is { } row)
        {
            Kind = row.Kind;
            Form = new ProviderTermRequest { Status = row.Status, Text = row.Text, SourceUrl = row.SourceUrl, VerifiedOn = row.VerifiedOn };
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id, CancellationToken cancellationToken)
    {
        if (ModelState.IsValid)
        {
            var result = await ProviderTermsHandler.UpsertAsync(db, outputCache, id, Kind, Form, clock.GetUtcNow(), cancellationToken);
            if (result.Status == WriteStatus.NotFound)
            {
                return NotFound();
            }

            if (result.Succeeded)
            {
                return LocalRedirect(PageUrl(id, "Saved " + result.Value!.Kind));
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

    public async Task<IActionResult> OnPostDeleteAsync(int id, string? kind, CancellationToken cancellationToken) =>
        await ProviderTermsHandler.DeleteAsync(db, outputCache, id, kind, clock.GetUtcNow(), cancellationToken)
            ? LocalRedirect(PageUrl(id, "Deleted " + kind))
            : NotFound();

    private string PageUrl(int id, string done) => admin.Url($"providers/{id}/terms") + "?done=" + Uri.EscapeDataString(done);

    private async Task<bool> LoadAsync(int id, CancellationToken cancellationToken)
    {
        var name = await AdminProviders.All(db).AsNoTracking().Where(p => p.Id == id).Select(p => p.Name).FirstOrDefaultAsync(cancellationToken);
        if (name is null)
        {
            return false;
        }

        ProviderId = id;
        ProviderName = name;
        Rows = await ProviderTermsHandler.ListAsync(db, id, cancellationToken);
        ViewData["Title"] = $"{name}: terms";
        return true;
    }
}
