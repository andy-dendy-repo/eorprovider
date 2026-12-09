using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Admin.EditProvider;

/// <summary>
/// Validates and saves a provider's core fields and services (never its facts or visibility), shared by the edit page and
/// <c>POST/PUT /api/admin/providers</c>. Hidden providers count for name and slug uniqueness. A save sets <c>UpdatedAt</c> and
/// evicts the public pages from the output cache. New providers are visible.
/// </summary>
public static partial class SaveProviderHandler
{
    /// <summary>
    /// Normalizes <paramref name="form"/> in place and returns its errors by <see cref="ProviderForm"/> property name (empty when
    /// valid): the attribute checks plus slug format, URL, year, entity model, services, country and uniqueness.
    /// </summary>
    public static async Task<Dictionary<string, List<string>>> ValidateAsync(
        AppDbContext db, int? providerId, ProviderForm form, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(form);
        form.Name = form.Name?.Trim();
        form.Slug = form.Slug?.Trim().ToLowerInvariant();
        form.Website = string.IsNullOrWhiteSpace(form.Website) ? null : form.Website.Trim();
        form.HeadquartersCountry = string.IsNullOrWhiteSpace(form.HeadquartersCountry) ? null : form.HeadquartersCountry.Trim().ToUpperInvariant();
        form.Services = form.Services.Select(s => s?.Trim().ToLowerInvariant() ?? string.Empty).Distinct().ToList();

        var errors = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        void Add(string field, string message)
        {
            if (!errors.TryGetValue(field, out var messages))
            {
                errors[field] = messages = [];
            }

            messages.Add(message);
        }

        var results = new List<ValidationResult>();
        Validator.TryValidateObject(form, new ValidationContext(form), results, validateAllProperties: true);
        foreach (var result in results)
        {
            foreach (var member in result.MemberNames)
            {
                Add(member, result.ErrorMessage ?? "Invalid.");
            }
        }

        if (!string.IsNullOrEmpty(form.Slug) && !SlugPattern().IsMatch(form.Slug))
        {
            Add(nameof(ProviderForm.Slug), "Use lowercase letters and digits separated by single hyphens, e.g. acme-global.");
        }

        if (form.Website is not null && Display.HttpUrl(form.Website) is null)
        {
            Add(nameof(ProviderForm.Website), "Enter an absolute http:// or https:// URL.");
        }

        var maxYear = now.Year + 1;
        if (form.FoundedYear is < 1800 || form.FoundedYear > maxYear)
        {
            Add(nameof(ProviderForm.FoundedYear), $"Enter a year between 1800 and {maxYear}.");
        }

        if (!Enum.IsDefined(form.EntityModel))
        {
            Add(nameof(ProviderForm.EntityModel), "Choose an entity model from the list.");
        }

        var services = form.Services;
        if (services.Count > 0
            && await db.Services.CountAsync(s => services.Contains(s.Slug), cancellationToken) != services.Count)
        {
            Add(nameof(ProviderForm.Services), "Choose services from the list.");
        }

        var country = form.HeadquartersCountry;
        if (country is not null && !await db.Countries.AnyAsync(c => c.Code == country, cancellationToken))
        {
            Add(nameof(ProviderForm.HeadquartersCountry), "Choose a country from the list.");
        }

        var providers = AdminProviders.All(db); // hidden providers hold their names and slugs too
        var name = form.Name;
        if (!string.IsNullOrEmpty(name))
        {
            var lowerName = name.ToLowerInvariant();
#pragma warning disable CA1304, CA1311, CA1862 // ToLower() is translated to SQLite lower(); culture does not apply.
            var taken = await providers.AnyAsync(p => p.Id != providerId && p.Name.ToLower() == lowerName, cancellationToken);
#pragma warning restore CA1304, CA1311, CA1862
            if (taken)
            {
                Add(nameof(ProviderForm.Name), "Another provider already has this name.");
            }
        }

        var slug = form.Slug;
        if (!string.IsNullOrEmpty(slug) && await providers.AnyAsync(p => p.Id != providerId && p.Slug == slug, cancellationToken))
        {
            Add(nameof(ProviderForm.Slug), "Another provider already uses this slug.");
        }

        return errors;
    }

    /// <summary>
    /// Saves a form that passed <see cref="ValidateAsync"/>: creates a provider when <paramref name="provider"/> is null, else
    /// updates it (loaded with <see cref="LoadAsync"/>). Returns the saved provider.
    /// </summary>
    public static async Task<Provider> SaveAsync(
        AppDbContext db, IOutputCacheStore outputCache, Provider? provider, ProviderForm form, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(outputCache);
        ArgumentNullException.ThrowIfNull(form);
        if (provider is null)
        {
            provider = new Provider { Name = form.Name! };
            db.Providers.Add(provider);
        }

        provider.Name = form.Name!;
        provider.Slug = form.Slug!;
        provider.Website = form.Website;
        provider.BasePriceUsd = form.BasePriceUsd;
        provider.CountriesCovered = form.CountriesCovered;
        provider.FoundedYear = form.FoundedYear;
        provider.HeadquartersCountry = form.HeadquartersCountry;
        provider.EntityModel = form.EntityModel;
        var serviceSlugs = form.Services;
        var serviceIds = await db.Services.Where(s => serviceSlugs.Contains(s.Slug)).Select(s => s.Id).ToListAsync(cancellationToken);
        provider.Services.RemoveAll(ps => !serviceIds.Contains(ps.ServiceId));
        foreach (var serviceId in serviceIds.Where(serviceId => !provider.Services.Exists(ps => ps.ServiceId == serviceId)))
        {
            provider.Services.Add(new ProviderService { ServiceId = serviceId });
        }

        provider.OwnedEntities = form.OwnedEntities;
        provider.UpdatedAt = now;
        await db.SaveChangesAsync(cancellationToken);
        await outputCache.EvictByTagAsync(SiteCache.ProvidersTag, cancellationToken); // public pages show the change now
        return provider;
    }

    /// <summary>The provider to update (hidden ones included) with its service links, tracked; null when the id is unknown.</summary>
    public static Task<Provider?> LoadAsync(AppDbContext db, int id, CancellationToken cancellationToken) =>
        AdminProviders.All(db).Include(p => p.Services).FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    /// <summary>Same format as the public route <c>/providers/{slug}</c>.</summary>
    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex SlugPattern();
}
