using System.Globalization;
using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Admin.EditProvider;

/// <summary>
/// <c>/{Admin:Path}/providers/new</c> creates a provider, <c>/{Admin:Path}/providers/{id}</c> edits its core fields (facts have
/// their own pages, linked with their counts; visibility has a Hide/Show button). Validation and save are
/// <see cref="SaveProviderHandler"/>, shared with the admin API. Invalid input answers 400 with the form and its errors. A save
/// redirects to the admin list (<c>?saved={slug}</c>).
/// </summary>
public sealed class EditProviderPageModel(AppDbContext db, IOutputCacheStore outputCache, TimeProvider clock, AdminSettings admin)
    : PageModel
{
    /// <summary>Route value for the create form.</summary>
    public const string NewId = "new";

    public static IReadOnlyList<EntityModel> EntityModelOptions { get; } = Enum.GetValues<EntityModel>();

    [BindProperty]
    public ProviderForm Form { get; set; } = new();

    /// <summary>Null on the create form.</summary>
    public int? ProviderId { get; private set; }

    /// <summary>Stored name of the provider being edited (unchanged by a failed POST); null on the create form.</summary>
    public string? StoredName { get; private set; }

    /// <summary>Stored slug, for the link to the public page; null on the create form.</summary>
    public string? StoredSlug { get; private set; }

    /// <summary>Whether the stored provider is shown on the public site; true on the create form.</summary>
    public bool IsVisible { get; private set; } = true;

    /// <summary>How many facts and aliases the stored provider has, for the links to their pages; null on the create form.</summary>
    public FactCounts? Facts { get; private set; }

    /// <summary>Service checkboxes: every row of the Services table, in display order.</summary>
    public IReadOnlyList<ServiceChoice> ServiceOptions { get; private set; } = [];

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
            var stored = await AdminProviders.All(db).AsNoTracking()
                .Where(p => p.Id == existingId)
                .Select(p => new
                {
                    Form = new ProviderForm
                    {
                        Name = p.Name,
                        Slug = p.Slug,
                        Website = p.Website,
                        BasePriceUsd = p.BasePriceUsd,
                        CountriesCovered = p.CountriesCovered,
                        FoundedYear = p.FoundedYear,
                        HeadquartersCountry = p.HeadquartersCountry,
                        EntityModel = p.EntityModel,
                        OwnedEntities = p.OwnedEntities,
                    },
                    Services = p.Services.OrderBy(ps => ps.Service!.SortOrder).Select(ps => ps.Service!.Slug).ToList(),
                    p.IsVisible,
                })
                .FirstOrDefaultAsync(cancellationToken);
            if (stored is null)
            {
                return NotFound();
            }

            Form = stored.Form;
            Form.Services = stored.Services;
            ProviderId = existingId;
            StoredName = stored.Form.Name;
            StoredSlug = stored.Form.Slug;
            IsVisible = stored.IsVisible;
        }

        return await FormPageAsync(cancellationToken);
    }

    public async Task<IActionResult> OnPostAsync(string id, CancellationToken cancellationToken)
    {
        if (!TryParseId(id, out var providerId))
        {
            return NotFound();
        }

        Provider? provider = null;
        if (providerId is { } existingId)
        {
            provider = await SaveProviderHandler.LoadAsync(db, existingId, cancellationToken);
            if (provider is null)
            {
                return NotFound();
            }

            ProviderId = existingId;
            StoredName = provider.Name;
            StoredSlug = provider.Slug;
            IsVisible = provider.IsVisible;
        }

        var errors = await SaveProviderHandler.ValidateAsync(db, providerId, Form, clock.GetUtcNow(), cancellationToken);
        foreach (var (field, messages) in errors)
        {
            // Binding already ran the attribute checks; add only what it did not report.
            var key = "Form." + field;
            var reported = ModelState.TryGetValue(key, out var entry) ? entry.Errors.Select(e => e.ErrorMessage).ToList() : [];
            foreach (var message in messages.Where(m => !reported.Contains(m)))
            {
                ModelState.AddModelError(key, message);
            }
        }

        if (!ModelState.IsValid)
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
            return await FormPageAsync(cancellationToken);
        }

        provider = await SaveProviderHandler.SaveAsync(db, outputCache, provider, Form, clock.GetUtcNow(), cancellationToken);
        return LocalRedirect(admin.Url() + "?saved=" + Uri.EscapeDataString(provider.Slug!));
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
        if (ProviderId is { } id)
        {
            Facts = await AdminProviders.All(db).AsNoTracking()
                .Where(p => p.Id == id)
                .Select(p => new FactCounts(p.Countries.Count, p.Terms.Count, p.Ratings.Count, p.Prices.Count, p.Aliases.Count))
                .FirstOrDefaultAsync(cancellationToken);
        }

        Countries = await db.Countries.AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CountryChoice(c.Code, c.Name))
            .ToListAsync(cancellationToken);
        ServiceOptions = await db.Services.AsNoTracking()
            .OrderBy(s => s.SortOrder)
            .Select(s => new ServiceChoice(s.Slug, s.Name))
            .ToListAsync(cancellationToken);
        ViewData["Title"] = StoredName is null ? "New provider" : $"Edit {StoredName}";
        return Page();
    }
}

/// <summary>Number of each kind of fact of a provider, shown on the links to the fact pages.</summary>
public sealed record FactCounts(int Countries, int Terms, int Ratings, int Prices, int Aliases);

/// <summary>One option of the headquarters country select.</summary>
public sealed record CountryChoice(string Code, string Name);

/// <summary>One service checkbox: the slug is the posted value.</summary>
public sealed record ServiceChoice(string Slug, string Name);
