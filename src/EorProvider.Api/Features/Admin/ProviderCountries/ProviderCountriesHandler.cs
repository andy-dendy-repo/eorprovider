using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Admin.ProviderCountries;

/// <summary>
/// Lists, upserts (by country code) and deletes the countries a provider covers. Shared by the admin API and the Countries tab.
/// Codes are ISO 3166-1 alpha-2 from the Countries table (case-insensitive). Rows written here are manual (<c>SourceItemId</c>
/// null). <c>CountriesCovered</c> is not recomputed (a core field).
/// </summary>
public static class ProviderCountriesHandler
{
    public static async Task<AdminResult<IReadOnlyList<CountryRow>>> ListAsync(AppDbContext db, int id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        if (!await db.Providers.IgnoreQueryFilters().AnyAsync(p => p.Id == id, cancellationToken))
        {
            return AdminResult.NotFound<IReadOnlyList<CountryRow>>();
        }

        var facts = await db.ProviderCountries.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.ProviderId == id)
            .Select(c => new { Fact = c, CountryName = c.Country!.Name })
            .ToListAsync(cancellationToken);
        IReadOnlyList<CountryRow> rows = facts
            .OrderBy(f => f.CountryName, StringComparer.Ordinal)
            .Select(f => ToRow(f.Fact, f.CountryName))
            .ToList();
        return AdminResult.Ok(rows);
    }

    public static async Task<AdminResult<CountryRow>> UpsertAsync(
        AppDbContext db,
        IOutputCacheStore outputCache,
        TimeProvider clock,
        int id,
        string? code,
        CountryInput? input,
        CancellationToken cancellationToken)
    {
        var provider = await AdminWrites.FindProviderAsync(db, id, cancellationToken);
        if (provider is null)
        {
            return AdminResult.NotFound<CountryRow>();
        }

        var errors = new AdminErrors();
        var countryCode = errors.Text(code, "countryCode", FieldLengths.CountryCode, required: true)?.ToUpperInvariant();
        var countryName = countryCode is null
            ? null
            : await db.Countries.Where(c => c.Code == countryCode).Select(c => c.Name).FirstOrDefaultAsync(cancellationToken);
        if (countryCode is not null && countryName is null)
        {
            errors.Add("countryCode", "Unknown country. Use an ISO 3166-1 alpha-2 code, e.g. DE.");
        }

        if (input is null)
        {
            errors.Add("body", "A JSON body is required.");
            return AdminResult.Invalid<CountryRow>(errors.Result);
        }

        var coverage = errors.EnumValue(input.Coverage, "coverage", CountryCoverage.Unknown);
        var legalEntityName = errors.Text(input.LegalEntityName, "legalEntityName", FieldLengths.LegalEntityName);
        var sourceUrl = errors.Url(input.SourceUrl, "sourceUrl", FieldLengths.Url);
        if (errors.Any)
        {
            return AdminResult.Invalid<CountryRow>(errors.Result);
        }

        var fact = await db.ProviderCountries.IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.ProviderId == id && c.CountryCode == countryCode, cancellationToken);
        if (fact is null)
        {
            fact = new ProviderCountry { ProviderId = id, CountryCode = countryCode! };
            db.ProviderCountries.Add(fact);
        }

        fact.Coverage = coverage;
        fact.LegalEntityName = legalEntityName;
        fact.SourceUrl = sourceUrl;
        fact.VerifiedOn = input.VerifiedOn;
        fact.SourceItemId = null; // manual from now on: imports never overwrite it
        await AdminWrites.SaveAsync(db, provider, outputCache, clock, cancellationToken);
        return AdminResult.Ok(ToRow(fact, countryName!));
    }

    public static async Task<AdminResult<string>> DeleteAsync(
        AppDbContext db, IOutputCacheStore outputCache, TimeProvider clock, int id, string? code, CancellationToken cancellationToken)
    {
        var provider = await AdminWrites.FindProviderAsync(db, id, cancellationToken);
        var countryCode = code?.Trim().ToUpperInvariant();
        var fact = provider is null || string.IsNullOrEmpty(countryCode)
            ? null
            : await db.ProviderCountries.IgnoreQueryFilters()
                .FirstOrDefaultAsync(c => c.ProviderId == id && c.CountryCode == countryCode, cancellationToken);
        if (provider is null || fact is null)
        {
            return AdminResult.NotFound<string>();
        }

        db.ProviderCountries.Remove(fact);
        await AdminWrites.SaveAsync(db, provider, outputCache, clock, cancellationToken);
        return AdminResult.Ok(fact.CountryCode);
    }

    /// <summary>Every country, by name (the select of the Countries tab).</summary>
    public static async Task<IReadOnlyList<CountryChoice>> ChoicesAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        return await db.Countries.AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CountryChoice(c.Code, c.Name))
            .ToListAsync(cancellationToken);
    }

    private static CountryRow ToRow(ProviderCountry c, string countryName) =>
        new(c.CountryCode, countryName, c.Coverage.ToString(), c.LegalEntityName, c.SourceUrl, c.VerifiedOn, c.SourceItemId);
}
