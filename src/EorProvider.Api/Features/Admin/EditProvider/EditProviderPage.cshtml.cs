using System.Globalization;
using System.Text.RegularExpressions;
using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Admin.EditProvider;

/// <summary>
/// <c>/{Admin:Path}/providers/new</c> creates a provider, <c>/{Admin:Path}/providers/{id}</c> edits its core fields (child facts
/// stay as they are). Invalid input answers 400 with the form and its errors. A save sets <c>UpdatedAt</c>, evicts the public
/// pages from the output cache and redirects to the admin list (<c>?saved={slug}</c>).
/// </summary>
public sealed partial class EditProviderPageModel(AppDbContext db, IOutputCacheStore outputCache, TimeProvider clock, AdminSettings admin)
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
            var stored = await db.Providers.AsNoTracking()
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
            provider = await db.Providers.Include(p => p.Services).FirstOrDefaultAsync(p => p.Id == existingId, cancellationToken);
            if (provider is null)
            {
                return NotFound();
            }

            ProviderId = existingId;
            StoredName = provider.Name;
            StoredSlug = provider.Slug;
        }

        await ValidateAsync(providerId, cancellationToken);
        if (!ModelState.IsValid)
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
            return await FormPageAsync(cancellationToken);
        }

        if (provider is null)
        {
            provider = new Provider { Name = Form.Name! };
            db.Providers.Add(provider);
        }

        provider.Name = Form.Name!;
        provider.Slug = Form.Slug!;
        provider.Website = Form.Website;
        provider.BasePriceUsd = Form.BasePriceUsd;
        provider.CountriesCovered = Form.CountriesCovered;
        provider.FoundedYear = Form.FoundedYear;
        provider.HeadquartersCountry = Form.HeadquartersCountry;
        provider.EntityModel = Form.EntityModel;
        var serviceSlugs = Form.Services;
        var serviceIds = await db.Services.Where(s => serviceSlugs.Contains(s.Slug)).Select(s => s.Id).ToListAsync(cancellationToken);
        provider.Services.RemoveAll(ps => !serviceIds.Contains(ps.ServiceId));
        foreach (var serviceId in serviceIds.Where(serviceId => !provider.Services.Exists(ps => ps.ServiceId == serviceId)))
        {
            provider.Services.Add(new ProviderService { ServiceId = serviceId });
        }

        provider.OwnedEntities = Form.OwnedEntities;
        provider.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(cancellationToken);
        await outputCache.EvictByTagAsync(SiteCache.ProvidersTag, cancellationToken); // public pages show the change now

        return LocalRedirect(admin.Url() + "?saved=" + Uri.EscapeDataString(provider.Slug));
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

    /// <summary>Normalizes <see cref="Form"/> in place and adds model errors (on top of the attribute checks done by binding).</summary>
    private async Task ValidateAsync(int? providerId, CancellationToken cancellationToken)
    {
        Form.Name = Form.Name?.Trim();
        Form.Slug = Form.Slug?.Trim().ToLowerInvariant();
        Form.Website = string.IsNullOrWhiteSpace(Form.Website) ? null : Form.Website.Trim();
        Form.HeadquartersCountry = string.IsNullOrWhiteSpace(Form.HeadquartersCountry) ? null : Form.HeadquartersCountry.Trim().ToUpperInvariant();
        Form.Services = Form.Services.Select(s => s?.Trim().ToLowerInvariant() ?? string.Empty).Distinct().ToList();

        if (!string.IsNullOrEmpty(Form.Slug) && !SlugPattern().IsMatch(Form.Slug))
        {
            ModelState.AddModelError("Form.Slug", "Use lowercase letters and digits separated by single hyphens, e.g. acme-global.");
        }

        if (Form.Website is not null && Display.HttpUrl(Form.Website) is null)
        {
            ModelState.AddModelError("Form.Website", "Enter an absolute http:// or https:// URL.");
        }

        var maxYear = clock.GetUtcNow().Year + 1;
        if (Form.FoundedYear is < 1800 || Form.FoundedYear > maxYear)
        {
            ModelState.AddModelError("Form.FoundedYear", $"Enter a year between 1800 and {maxYear}.");
        }

        if (!Enum.IsDefined(Form.EntityModel))
        {
            ModelState.AddModelError("Form.EntityModel", "Choose an entity model from the list.");
        }

        var services = Form.Services;
        if (services.Count > 0
            && await db.Services.CountAsync(s => services.Contains(s.Slug), cancellationToken) != services.Count)
        {
            ModelState.AddModelError("Form.Services", "Choose services from the list.");
        }

        var country = Form.HeadquartersCountry;
        if (country is not null && !await db.Countries.AnyAsync(c => c.Code == country, cancellationToken))
        {
            ModelState.AddModelError("Form.HeadquartersCountry", "Choose a country from the list.");
        }

        var name = Form.Name;
        if (!string.IsNullOrEmpty(name))
        {
            var lowerName = name.ToLowerInvariant();
#pragma warning disable CA1304, CA1311, CA1862 // ToLower() is translated to SQLite lower(); culture does not apply.
            var taken = await db.Providers.AnyAsync(p => p.Id != providerId && p.Name.ToLower() == lowerName, cancellationToken);
#pragma warning restore CA1304, CA1311, CA1862
            if (taken)
            {
                ModelState.AddModelError("Form.Name", "Another provider already has this name.");
            }
        }

        var slug = Form.Slug;
        if (!string.IsNullOrEmpty(slug) && await db.Providers.AnyAsync(p => p.Id != providerId && p.Slug == slug, cancellationToken))
        {
            ModelState.AddModelError("Form.Slug", "Another provider already uses this slug.");
        }
    }

    /// <summary>Same format as the public route <c>/providers/{slug}</c>.</summary>
    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex SlugPattern();
}

/// <summary>One option of the headquarters country select.</summary>
public sealed record CountryChoice(string Code, string Name);

/// <summary>One service checkbox: the slug is the posted value.</summary>
public sealed record ServiceChoice(string Slug, string Name);
