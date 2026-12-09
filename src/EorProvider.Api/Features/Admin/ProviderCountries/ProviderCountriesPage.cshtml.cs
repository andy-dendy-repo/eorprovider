using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Admin.ProviderCountries;

/// <summary>
/// <c>/{Admin:Path}/providers/{id}/countries</c>: the provider's country facts with Edit (<c>?edit={code}</c> prefills the form)
/// and Delete, and a form that adds or replaces one country. Writes go through <see cref="ProviderCountriesHandler"/> (shared
/// with the admin API); invalid input answers 400 with the errors.
/// </summary>
public sealed class ProviderCountriesPageModel(AppDbContext db, IOutputCacheStore outputCache, TimeProvider clock, AdminSettings admin)
    : PageModel
{
    public static IReadOnlyList<string> CoverageOptions { get; } = ApiEnums.Names<CountryCoverage>();

    [BindProperty]
    public ProviderCountryRequest Form { get; set; } = new();

    /// <summary>Country of the form (alpha-2).</summary>
    [BindProperty]
    public string? Code { get; set; }

    /// <summary>Country whose row prefills the form.</summary>
    [BindProperty(SupportsGet = true, Name = "edit")]
    public string? Edit { get; set; }

    /// <summary>Notice of the previous write, e.g. "Saved DE".</summary>
    [BindProperty(SupportsGet = true, Name = "done")]
    public string? Done { get; set; }

    public int ProviderId { get; private set; }

    public string ProviderName { get; private set; } = string.Empty;

    public IReadOnlyList<ProviderCountryRow> Rows { get; private set; } = [];

    public IReadOnlyList<CountryChoice> Countries { get; private set; } = [];

    public IReadOnlyList<string> Errors { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(int id, CancellationToken cancellationToken)
    {
        if (!await LoadAsync(id, cancellationToken))
        {
            return NotFound();
        }

        if (Rows.FirstOrDefault(r => string.Equals(r.CountryCode, Edit, StringComparison.OrdinalIgnoreCase)) is { } row)
        {
            Code = row.CountryCode;
            Form = new ProviderCountryRequest
            {
                Coverage = row.Coverage,
                LegalEntityName = row.LegalEntityName,
                SourceUrl = row.SourceUrl,
                VerifiedOn = row.VerifiedOn,
            };
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id, CancellationToken cancellationToken)
    {
        if (ModelState.IsValid)
        {
            var result = await ProviderCountriesHandler.UpsertAsync(db, outputCache, id, Code, Form, clock.GetUtcNow(), cancellationToken);
            if (result.Status == WriteStatus.NotFound)
            {
                return NotFound();
            }

            if (result.Succeeded)
            {
                return LocalRedirect(PageUrl(id, "Saved " + result.Value!.CountryCode));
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

    public async Task<IActionResult> OnPostDeleteAsync(int id, string? code, CancellationToken cancellationToken) =>
        await ProviderCountriesHandler.DeleteAsync(db, outputCache, id, code, clock.GetUtcNow(), cancellationToken)
            ? LocalRedirect(PageUrl(id, "Deleted " + code?.Trim().ToUpperInvariant()))
            : NotFound();

    private string PageUrl(int id, string done) => admin.Url($"providers/{id}/countries") + "?done=" + Uri.EscapeDataString(done);

    private async Task<bool> LoadAsync(int id, CancellationToken cancellationToken)
    {
        var name = await AdminProviders.All(db).AsNoTracking().Where(p => p.Id == id).Select(p => p.Name).FirstOrDefaultAsync(cancellationToken);
        if (name is null)
        {
            return false;
        }

        ProviderId = id;
        ProviderName = name;
        Rows = await ProviderCountriesHandler.ListAsync(db, id, cancellationToken);
        Countries = (await db.Countries.AsNoTracking().Select(c => new CountryChoice(c.Code, c.Name)).ToListAsync(cancellationToken))
            .OrderBy(c => c.Name, StringComparer.InvariantCulture)
            .ToList();
        ViewData["Title"] = $"{name}: countries";
        return true;
    }
}

/// <summary>One option of the country select.</summary>
public sealed record CountryChoice(string Code, string Name);
