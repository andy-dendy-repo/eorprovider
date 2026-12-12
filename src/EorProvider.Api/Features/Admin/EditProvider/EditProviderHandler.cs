using System.Text.RegularExpressions;
using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Admin.EditProvider;

/// <summary>
/// Reads, creates and updates a provider's core fields (child facts, services and visibility stay as they are). Shared by the
/// admin API and the Core tab. All validation lives here: name and slug required and unique, slug format, http(s) website,
/// plain-text description (<see cref="NormalizeDescription"/>, at most <see cref="FieldLengths.ProviderDescription"/> characters),
/// number ranges (including the public list <c>SortOrder</c>), founded year, entity model name, headquarters country from the Countries table. A save sets
/// <c>UpdatedAt</c> and evicts the public pages. Hidden providers are included.
/// </summary>
public static partial class EditProviderHandler
{
    public static async Task<AdminResult<ProviderCore>> GetAsync(AppDbContext db, int id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        var provider = await db.Providers.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
        return provider is null ? AdminResult.NotFound<ProviderCore>() : AdminResult.Ok(ToCore(provider));
    }

    public static Task<AdminResult<ProviderCore>> CreateAsync(
        AppDbContext db, IOutputCacheStore outputCache, TimeProvider clock, ProviderInput? input, CancellationToken cancellationToken) =>
        SaveAsync(db, outputCache, clock, providerId: null, input, cancellationToken);

    public static Task<AdminResult<ProviderCore>> UpdateAsync(
        AppDbContext db, IOutputCacheStore outputCache, TimeProvider clock, int id, ProviderInput? input, CancellationToken cancellationToken) =>
        SaveAsync(db, outputCache, clock, id, input, cancellationToken);

    /// <summary>Options of the headquarters select, by name.</summary>
    public static async Task<IReadOnlyList<CountryChoice>> CountryChoicesAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        return await db.Countries.AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CountryChoice(c.Code, c.Name))
            .ToListAsync(cancellationToken);
    }

    private static async Task<AdminResult<ProviderCore>> SaveAsync(
        AppDbContext db,
        IOutputCacheStore outputCache,
        TimeProvider clock,
        int? providerId,
        ProviderInput? input,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(clock);

        Provider? provider = null;
        if (providerId is { } id)
        {
            provider = await AdminWrites.FindProviderAsync(db, id, cancellationToken);
            if (provider is null)
            {
                return AdminResult.NotFound<ProviderCore>();
            }
        }

        if (input is null)
        {
            return AdminResult.Invalid<ProviderCore>("body", "A JSON body is required.");
        }

        var errors = new AdminErrors();
        var name = errors.Text(input.Name, "name", FieldLengths.Name, required: true, "Enter the provider name.");
        var slug = errors.Text(input.Slug, "slug", FieldLengths.Slug, required: true, "Enter a slug.")?.ToLowerInvariant();
        var website = errors.Url(input.Website, "website", FieldLengths.Website);
        var description = NormalizeDescription(input.Description);
        if (description?.Length > FieldLengths.ProviderDescription)
        {
            errors.Add("description", $"At most {FieldLengths.ProviderDescription} characters.");
        }

        errors.Range(input.BasePriceUsd, "basePriceUsd", 0, ProviderInput.MaxPriceUsd);
        errors.Range(input.CountriesCovered, "countriesCovered", 0, ProviderInput.MaxCountries);
        errors.Range(input.OwnedEntities, "ownedEntities", 0, ProviderInput.MaxCountries);
        errors.Range(input.SortOrder, "sortOrder", 0, ProviderInput.MaxSortOrder);
        var maxYear = clock.GetUtcNow().Year + 1;
        if (input.FoundedYear is < 1800 || input.FoundedYear > maxYear)
        {
            errors.Add("foundedYear", $"Enter a year between 1800 and {maxYear}.");
        }

        var entityModel = errors.EnumValue(input.EntityModel, "entityModel", EntityModel.Unknown);
        var country = errors.Text(input.HeadquartersCountry, "headquartersCountry", FieldLengths.CountryCode)?.ToUpperInvariant();
        if (slug is not null && !SlugPattern().IsMatch(slug))
        {
            errors.Add("slug", "Use lowercase letters and digits separated by single hyphens, e.g. acme-global.");
        }

        if (country is not null && !await AdminWrites.CountryExistsAsync(db, country, cancellationToken))
        {
            errors.Add("headquartersCountry", "Choose a country from the list (ISO 3166-1 alpha-2 code).");
        }

        if (name is not null)
        {
            var lowerName = name.ToLowerInvariant();
#pragma warning disable CA1304, CA1311, CA1862 // ToLower() is translated to SQLite lower(); culture does not apply.
            var taken = await db.Providers.IgnoreQueryFilters()
                .AnyAsync(p => p.Id != providerId && p.Name.ToLower() == lowerName, cancellationToken);
#pragma warning restore CA1304, CA1311, CA1862
            if (taken)
            {
                errors.Add("name", "Another provider already has this name.");
            }
        }

        if (slug is not null
            && await db.Providers.IgnoreQueryFilters().AnyAsync(p => p.Id != providerId && p.Slug == slug, cancellationToken))
        {
            errors.Add("slug", "Another provider already uses this slug.");
        }

        if (errors.Any)
        {
            return AdminResult.Invalid<ProviderCore>(errors.Result);
        }

        if (provider is null)
        {
            provider = new Provider { Name = name! };
            db.Providers.Add(provider);
        }

        provider.Name = name!;
        provider.Slug = slug!;
        provider.Website = website;
        provider.Description = description;
        provider.BasePriceUsd = input.BasePriceUsd;
        provider.CountriesCovered = input.CountriesCovered;
        provider.FoundedYear = input.FoundedYear;
        provider.HeadquartersCountry = country;
        provider.EntityModel = entityModel;
        provider.OwnedEntities = input.OwnedEntities;
        provider.SortOrder = input.SortOrder;
        await AdminWrites.SaveAsync(db, provider, outputCache, clock, cancellationToken);
        return AdminResult.Ok(ToCore(provider));
    }

    private static ProviderCore ToCore(Provider p) => new(
        p.Id,
        p.Name,
        p.Slug,
        p.Website,
        p.Description,
        p.BasePriceUsd,
        p.CountriesCovered,
        p.FoundedYear,
        p.HeadquartersCountry,
        p.EntityModel.ToString(),
        p.OwnedEntities,
        p.SortOrder,
        p.IsVisible,
        p.UpdatedAt);

    /// <summary>
    /// Plain-text description as stored: line endings become <c>\n</c>, trailing spaces of each line and the whole text are
    /// trimmed, and runs of blank lines collapse to one blank line (the paragraph separator). Empty → null.
    /// </summary>
    public static string? NormalizeDescription(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var lines = value.ReplaceLineEndings("\n").Split('\n').Select(line => line.TrimEnd());
        return BlankLines().Replace(string.Join('\n', lines), "\n\n").Trim();
    }

    /// <summary>Same format as the public route <c>/providers/{slug}</c>.</summary>
    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex SlugPattern();

    [GeneratedRegex("\n{3,}", RegexOptions.CultureInvariant)]
    private static partial Regex BlankLines();
}
