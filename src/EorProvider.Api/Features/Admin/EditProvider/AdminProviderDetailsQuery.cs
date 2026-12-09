using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Admin.EditProvider;

/// <summary>
/// One provider for the admin API (hidden ones included): core fields, services, visibility, every fact with its id and
/// <c>manual</c> flag (entered by hand, never overwritten by imports), aliases and the source pages it was imported from.
/// Small AsNoTracking projections; enums, decimals and dates are ordered in memory (SQLite cannot order them safely).
/// </summary>
public static class AdminProviderDetailsQuery
{
    public static async Task<AdminProviderDetails?> HandleAsync(AppDbContext db, int id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        var provider = await AdminProviders.All(db).AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new
            {
                p.Id,
                p.Slug,
                p.Name,
                p.Website,
                p.BasePriceUsd,
                p.CountriesCovered,
                p.FoundedYear,
                p.HeadquartersCountry,
                p.EntityModel,
                p.OwnedEntities,
                Services = p.Services.OrderBy(ps => ps.Service!.SortOrder).Select(ps => ps.Service!.Slug).ToList(),
                p.IsVisible,
                p.UpdatedAt,
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (provider is null)
        {
            return null;
        }

        var countries = (await db.ProviderCountries.AsNoTracking()
                .Where(f => f.ProviderId == id)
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
                .ToListAsync(cancellationToken))
            .OrderBy(f => f.CountryName, StringComparer.InvariantCulture)
            .Select(f => new AdminCountryFact(
                f.Id, f.CountryCode, f.CountryName, ApiEnums.Name(f.Coverage), f.LegalEntityName, f.SourceUrl, f.VerifiedOn, f.Manual))
            .ToList();

        var terms = (await db.ProviderTerms.AsNoTracking()
                .Where(f => f.ProviderId == id)
                .Select(f => new { f.Id, f.Kind, f.Status, f.Text, f.SourceUrl, f.VerifiedOn, Manual = f.SourceItemId == null })
                .ToListAsync(cancellationToken))
            .OrderBy(f => f.Kind)
            .Select(f => new AdminTermFact(
                f.Id, ApiEnums.Name(f.Kind), ApiEnums.Name(f.Status), f.Text, f.SourceUrl, f.VerifiedOn, f.Manual))
            .ToList();

        var ratings = (await db.ProviderRatings.AsNoTracking()
                .Where(f => f.ProviderId == id)
                .Select(f => new { f.Id, f.Platform, f.Score, f.Scale, f.ReviewCount, f.SourceUrl, f.VerifiedOn, Manual = f.SourceItemId == null })
                .ToListAsync(cancellationToken))
            .OrderBy(f => f.Platform)
            .Select(f => new AdminRatingFact(
                f.Id, ApiEnums.Name(f.Platform), f.Score, f.Scale, f.ReviewCount, f.SourceUrl, f.VerifiedOn, f.Manual))
            .ToList();

        var prices = (await db.ProviderPrices.AsNoTracking()
                .Where(f => f.ProviderId == id)
                .Select(f => new
                {
                    f.Id,
                    f.Service,
                    f.Plan,
                    f.CountryCode,
                    f.Status,
                    f.AmountMinor,
                    f.Currency,
                    f.AmountUsdMinor,
                    f.Period,
                    f.Billing,
                    f.IsStartingPrice,
                    f.AsStated,
                    f.SourceUrl,
                    f.VerifiedOn,
                    Manual = f.SourceItemId == null,
                })
                .ToListAsync(cancellationToken))
            .OrderBy(f => f.Service)
            .ThenBy(f => f.CountryCode, StringComparer.Ordinal)
            .ThenBy(f => f.Plan, StringComparer.Ordinal)
            .ThenBy(f => f.Id)
            .Select(f => new AdminPriceFact(
                f.Id,
                ApiEnums.Name(f.Service),
                f.Plan,
                f.CountryCode,
                ApiEnums.Name(f.Status),
                f.AmountMinor / 100m,
                f.Currency,
                f.AmountUsdMinor / 100m,
                ApiEnums.Name(f.Period),
                ApiEnums.Name(f.Billing),
                f.IsStartingPrice,
                f.AsStated,
                f.SourceUrl,
                f.VerifiedOn,
                f.Manual))
            .ToList();

        var aliases = await db.ProviderAliases.AsNoTracking()
            .Where(a => a.ProviderId == id)
            .OrderBy(a => a.Alias)
            .Select(a => new AdminAlias(a.Id, a.Alias))
            .ToListAsync(cancellationToken);

        var sources = (await db.SourceItems.AsNoTracking()
                .Where(s => s.ProviderId == id)
                .Select(s => new { SourceKey = s.Source.Key, s.Url, s.LastFetchedAt })
                .ToListAsync(cancellationToken))
            .OrderBy(s => s.SourceKey, StringComparer.Ordinal)
            .ThenBy(s => s.Url, StringComparer.Ordinal)
            .Select(s => new AdminSource(s.SourceKey, s.Url, s.LastFetchedAt))
            .ToList();

        return new AdminProviderDetails(
            provider.Id,
            provider.Slug,
            provider.Name,
            provider.Website,
            provider.BasePriceUsd,
            provider.CountriesCovered,
            provider.FoundedYear,
            provider.HeadquartersCountry,
            ApiEnums.Name(provider.EntityModel),
            provider.OwnedEntities,
            provider.Services,
            provider.IsVisible,
            provider.UpdatedAt,
            countries,
            prices,
            terms,
            ratings,
            aliases,
            sources);
    }
}
