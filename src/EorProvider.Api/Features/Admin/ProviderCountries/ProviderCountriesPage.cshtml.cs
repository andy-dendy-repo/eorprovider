using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;

namespace EorProvider.Api.Features.Admin.ProviderCountries;

/// <summary>
/// Countries tab <c>/{Admin:Path}/providers/{id}/countries</c>: the country rows, an add-or-save form (<c>?handler=upsert</c>,
/// prefilled by <c>?edit={code}</c>) and a delete button per row (<c>?handler=delete&amp;code=</c>), all through
/// <see cref="ProviderCountriesHandler"/>. Writes redirect back with a notice; invalid input answers 400 with the form.
/// </summary>
public sealed class ProviderCountriesPageModel(AppDbContext db, IOutputCacheStore outputCache, TimeProvider clock, AdminSettings admin)
    : PageModel
{
    public static IReadOnlyList<string> CoverageOptions { get; } = Enum.GetNames<CountryCoverage>();

    [BindProperty]
    public CountryInput Input { get; set; } = new();

    /// <summary>The country of the form (posted as <c>code</c>).</summary>
    [BindProperty(Name = "code")]
    public string? Code { get; set; }

    public ProviderAdminHeader Header { get; private set; } = null!;

    public IReadOnlyList<CountryRow> Rows { get; private set; } = [];

    public IReadOnlyList<CountryChoice> Choices { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(int id, string? edit, CancellationToken cancellationToken)
    {
        if (!await LoadAsync(id, cancellationToken))
        {
            return NotFound();
        }

        if (Rows.FirstOrDefault(r => string.Equals(r.CountryCode, edit, StringComparison.OrdinalIgnoreCase)) is { } row)
        {
            Code = row.CountryCode;
            Input = new CountryInput
            {
                Coverage = row.Coverage,
                LegalEntityName = row.LegalEntityName,
                SourceUrl = row.SourceUrl,
                VerifiedOn = row.VerifiedOn,
            };
        }

        return Page();
    }

    public async Task<IActionResult> OnPostUpsertAsync(int id, CancellationToken cancellationToken)
    {
        var result = ModelState.IsValid
            ? await ProviderCountriesHandler.UpsertAsync(db, outputCache, clock, id, Code, Input, cancellationToken)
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
        var result = await ProviderCountriesHandler.DeleteAsync(db, outputCache, clock, id, Code, cancellationToken);
        return result.IsOk ? TabRedirect(id, "deleted") : NotFound();
    }

    private LocalRedirectResult TabRedirect(int id, string notice) =>
        LocalRedirect(admin.Url(ProviderAdminTabs.Url(id, ProviderAdminTabs.Countries)) + "?notice=" + notice);

    private async Task<bool> LoadAsync(int id, CancellationToken cancellationToken)
    {
        var header = await AdminWrites.HeaderAsync(db, id, ProviderAdminTabs.Countries, cancellationToken);
        var rows = await ProviderCountriesHandler.ListAsync(db, id, cancellationToken);
        if (header is null || !rows.IsOk)
        {
            return false;
        }

        Header = header;
        Rows = rows.Value!;
        Choices = await ProviderCountriesHandler.ChoicesAsync(db, cancellationToken);
        ViewData["Title"] = $"Countries of {header.Name}";
        return true;
    }
}
