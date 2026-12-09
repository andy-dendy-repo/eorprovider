using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Admin.ProviderCountries;

/// <summary>
/// A provider's country facts (one row per country), shared by the admin countries page and
/// <c>/api/admin/providers/{id}/countries/{code}</c>. A row written here is manual (<c>SourceItemId</c> null): imports never
/// overwrite it. Writes set the provider's <c>UpdatedAt</c> and evict the public pages; they do not change
/// <c>CountriesCovered</c>.
/// </summary>
public static class ProviderCountriesHandler
{
    public static async Task<IReadOnlyList<ProviderCountryRow>> ListAsync(AppDbContext db, int providerId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        var rows = await db.ProviderCountries.AsNoTracking()
            .Where(f => f.ProviderId == providerId)
            .Select(f => new
            {
                f.Id,
                f.CountryCode,
                CountryName = f.Country!.Name,
                f.Coverage,
                f.LegalEntityName,
                f.SourceUrl,
                f.VerifiedOn,
                Manual = f.SourceItemId == null,
            })
            .ToListAsync(cancellationToken);
        return rows
            .OrderBy(f => f.CountryName, StringComparer.InvariantCulture)
            .Select(f => new ProviderCountryRow(
                f.Id, f.CountryCode, f.CountryName, ApiEnums.Name(f.Coverage), f.LegalEntityName, f.SourceUrl, f.VerifiedOn, f.Manual))
            .ToList();
    }

    /// <summary>Creates or replaces the provider's row for country <paramref name="code"/> (ISO 3166-1 alpha-2 from the Countries table).</summary>
    public static async Task<WriteResult<ProviderCountryRow>> UpsertAsync(
        AppDbContext db,
        IOutputCacheStore outputCache,
        int providerId,
        string? code,
        ProviderCountryRequest request,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(request);
        if (!await AdminProviders.ExistsAsync(db, providerId, cancellationToken))
        {
            return WriteResult.NotFound<ProviderCountryRow>();
        }

        var errors = new FieldErrors();
        var countryCode = code?.Trim().ToUpperInvariant() ?? string.Empty;
        var country = countryCode.Length == FieldLengths.CountryCode
            ? await db.Countries.AsNoTracking().FirstOrDefaultAsync(c => c.Code == countryCode, cancellationToken)
            : null;
        if (country is null)
        {
            errors.Add("code", "Unknown country. Use an ISO 3166-1 alpha-2 code, e.g. DE.");
        }

        var coverage = errors.Enum(request.Coverage, "coverage", CountryCoverage.Unknown);
        var legalEntityName = errors.Text(request.LegalEntityName, "legalEntityName", FieldLengths.LegalEntityName);
        var sourceUrl = errors.HttpUrl(request.SourceUrl, "sourceUrl", FieldLengths.Url);
        if (errors.Any)
        {
            return WriteResult.Invalid<ProviderCountryRow>(errors);
        }

        var row = await db.ProviderCountries
            .FirstOrDefaultAsync(f => f.ProviderId == providerId && f.CountryCode == countryCode, cancellationToken);
        var created = row is null;
        if (row is null)
        {
            row = new ProviderCountry { ProviderId = providerId, CountryCode = countryCode };
            db.ProviderCountries.Add(row);
        }

        row.Coverage = coverage;
        row.LegalEntityName = legalEntityName;
        row.SourceUrl = sourceUrl;
        row.VerifiedOn = request.VerifiedOn;
        row.SourceItemId = null; // manual from now on: imports leave it alone
        await db.SaveChangesAsync(cancellationToken);
        await AdminProviders.ChangedAsync(db, outputCache, providerId, now, cancellationToken);

        return WriteResult.Saved(
            new ProviderCountryRow(
                row.Id, row.CountryCode, country!.Name, ApiEnums.Name(row.Coverage), row.LegalEntityName, row.SourceUrl, row.VerifiedOn, true),
            created);
    }

    /// <summary>Removes the provider's row for <paramref name="code"/>; false when the provider or the row does not exist.</summary>
    public static async Task<bool> DeleteAsync(
        AppDbContext db, IOutputCacheStore outputCache, int providerId, string? code, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        var countryCode = code?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!await AdminProviders.ExistsAsync(db, providerId, cancellationToken))
        {
            return false;
        }

        var deleted = await db.ProviderCountries
            .Where(f => f.ProviderId == providerId && f.CountryCode == countryCode)
            .ExecuteDeleteAsync(cancellationToken);
        if (deleted == 0)
        {
            return false;
        }

        await AdminProviders.ChangedAsync(db, outputCache, providerId, now, cancellationToken);
        return true;
    }
}

/// <summary>
/// Body of <c>PUT /api/admin/providers/{id}/countries/{code}</c> (and the admin countries form). Enum values are kebab-case.
/// </summary>
public sealed class ProviderCountryRequest
{
    [System.ComponentModel.Description("unknown (default), owned-entity or partner.")]
    public string? Coverage { get; set; }

    public string? LegalEntityName { get; set; }

    [System.ComponentModel.Description("The vendor page that states the fact.")]
    public string? SourceUrl { get; set; }

    public DateOnly? VerifiedOn { get; set; }
}

/// <summary>A country fact. <c>manual</c>: entered by hand, never overwritten by imports.</summary>
public sealed record ProviderCountryRow(
    int Id, string CountryCode, string CountryName, string Coverage, string? LegalEntityName, string? SourceUrl, DateOnly? VerifiedOn, bool Manual);
