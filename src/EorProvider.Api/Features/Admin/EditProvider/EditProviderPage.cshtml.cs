using System.Globalization;
using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;

namespace EorProvider.Api.Features.Admin.EditProvider;

/// <summary>
/// Core tab: <c>/{Admin:Path}/providers/new</c> creates a provider, <c>/{Admin:Path}/providers/{id}</c> edits its core fields,
/// both through <see cref="EditProviderHandler"/> (same rules as the admin API). Invalid input answers 400 with the form and
/// its errors. A save redirects to the admin list (<c>?saved={slug}</c>).
/// </summary>
public sealed class EditProviderPageModel(AppDbContext db, IOutputCacheStore outputCache, TimeProvider clock, AdminSettings admin)
    : PageModel
{
    /// <summary>Route value for the create form.</summary>
    public const string NewId = "new";

    public static IReadOnlyList<EntityModel> EntityModelOptions { get; } = Enum.GetValues<EntityModel>();

    [BindProperty]
    public ProviderInput Input { get; set; } = new();

    /// <summary>Header and tabs of the stored provider (unchanged by a failed POST); null on the create form.</summary>
    public ProviderAdminHeader? Header { get; private set; }

    /// <summary>Options of the headquarters <c>&lt;select&gt;</c>, by name.</summary>
    public IReadOnlyList<CountryChoice> Countries { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(string id, CancellationToken cancellationToken)
    {
        if (!TryParseId(id, out var providerId))
        {
            return NotFound();
        }

        if (providerId is { } existingId)
        {
            var stored = await EditProviderHandler.GetAsync(db, existingId, cancellationToken);
            Header = await AdminWrites.HeaderAsync(db, existingId, ProviderAdminTabs.Core, cancellationToken);
            if (!stored.IsOk || Header is null)
            {
                return NotFound();
            }

            var p = stored.Value!;
            Input = new ProviderInput
            {
                Name = p.Name,
                Slug = p.Slug,
                Website = p.Website,
                Description = p.Description,
                BasePriceUsd = p.BasePriceUsd,
                CountriesCovered = p.CountriesCovered,
                FoundedYear = p.FoundedYear,
                HeadquartersCountry = p.HeadquartersCountry,
                EntityModel = p.EntityModel,
                OwnedEntities = p.OwnedEntities,
                SortOrder = p.SortOrder,
            };
        }

        return await FormPageAsync(cancellationToken);
    }

    public async Task<IActionResult> OnPostAsync(string id, CancellationToken cancellationToken)
    {
        if (!TryParseId(id, out var providerId))
        {
            return NotFound();
        }

        if (providerId is { } existingId)
        {
            Header = await AdminWrites.HeaderAsync(db, existingId, ProviderAdminTabs.Core, cancellationToken);
            if (Header is null)
            {
                return NotFound();
            }
        }

        if (!ModelState.IsValid) // values that did not bind, e.g. letters in a number field
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
            return await FormPageAsync(cancellationToken);
        }

        var result = providerId is { } updateId
            ? await EditProviderHandler.UpdateAsync(db, outputCache, clock, updateId, Input, cancellationToken)
            : await EditProviderHandler.CreateAsync(db, outputCache, clock, Input, cancellationToken);
        switch (result.Outcome)
        {
            case AdminOutcome.NotFound:
                return NotFound();
            case AdminOutcome.Invalid:
                result.CopyErrorsTo(ModelState);
                Response.StatusCode = StatusCodes.Status400BadRequest;
                return await FormPageAsync(cancellationToken);
            default:
                return LocalRedirect(admin.Url() + "?saved=" + Uri.EscapeDataString(result.Value!.Slug ?? string.Empty));
        }
    }

    /// <summary><c>new</c> → null; a positive int → that id; anything else is not a valid id.</summary>
    private static bool TryParseId(string id, out int? providerId)
    {
        providerId = null;
        if (id == NewId)
        {
            return true;
        }

        if (int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) && parsed > 0)
        {
            providerId = parsed;
            return true;
        }

        return false;
    }

    private async Task<PageResult> FormPageAsync(CancellationToken cancellationToken)
    {
        Countries = await EditProviderHandler.CountryChoicesAsync(db, cancellationToken);
        ViewData["Title"] = Header is null ? "New provider" : $"Edit {Header.Name}";
        return Page();
    }
}
