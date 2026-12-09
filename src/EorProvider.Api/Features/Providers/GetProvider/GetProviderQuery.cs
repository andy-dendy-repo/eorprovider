using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Providers.GetProvider;

/// <summary>
/// Loads one provider by slug with its facts, directory sources and alternatives. Shared by the JSON endpoint and the page.
/// Each part is a small AsNoTracking projection; enums and dates are ordered in memory (SQLite cannot order DateOnly/decimal safely),
/// and country names too (culture-aware, so "Åland Islands" sorts under A).
/// </summary>
public static class GetProviderQuery
{
    public const int MaxAlternatives = 5;

    public static async Task<ProviderDetails?> HandleAsync(AppDbContext db, string slug, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(slug);

        var provider = await db.Providers.AsNoTracking()
            .Where(p => p.Slug == slug)
            .Select(p => new
            {
                p.Id,
                p.Name,
                p.Website,
                p.BasePriceUsd,
                p.CountriesCovered,
                p.FoundedYear,
                p.HeadquartersCountry,
                HeadquartersCountryName = p.Headquarters == null ? null : p.Headquarters.Name,
                p.EntityModel,
                p.Services,
                p.OwnedEntities,
                p.UpdatedAt,
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (provider is null)
        {
            return null;
        }

        var id = provider.Id;
        var ownName = provider.Name.Trim().ToLowerInvariant();
        var aliases = (await db.ProviderAliases.AsNoTracking()
                .Where(a => a.ProviderId == id)
                .Select(a => a.Alias)
                .ToListAsync(cancellationToken))
            .Where(alias => alias != ownName)
            .Order(StringComparer.Ordinal)
            .ToList();

        var prices = (await db.ProviderPrices.AsNoTracking()
                .Where(f => f.ProviderId == id)
                .Select(f => new
                {
                    f.Service,
                    f.Plan,
                    f.CountryCode,
                    CountryName = f.Country == null ? null : f.Country.Name,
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
                })
                .ToListAsync(cancellationToken))
            .OrderBy(f => f.Service)
            .ThenBy(f => f.CountryCode is not null)
            .ThenBy(f => f.CountryName, StringComparer.InvariantCulture)
            .ThenBy(f => f.AmountUsdMinor ?? f.AmountMinor ?? long.MaxValue)
            .ThenBy(f => f.Plan, StringComparer.Ordinal)
            .ToList();

        // The row behind BasePriceUsd: published global EOR price per employee-month (same filter as the import).
        var basePrice = prices
            .Where(f => f.Service == ServiceKind.Eor && f.Status == PriceStatus.Published
                && f.Period == PricePeriod.PerEmployeeMonth && f.CountryCode is null)
            .OrderBy(f => f.AmountUsdMinor ?? (f.Currency == "USD" ? f.AmountMinor : null) ?? long.MaxValue)
            .FirstOrDefault();

        var terms = (await db.ProviderTerms.AsNoTracking()
                .Where(f => f.ProviderId == id)
                .Select(f => new { f.Kind, f.Status, f.Text, f.SourceUrl, f.VerifiedOn })
                .ToListAsync(cancellationToken))
            .OrderBy(f => f.Kind)
            .Select(f => new ProviderTermDetails(f.Kind.ToString(), f.Status.ToString(), f.Text, f.SourceUrl, f.VerifiedOn))
            .ToList();

        var countries = (await db.ProviderCountries.AsNoTracking()
                .Where(f => f.ProviderId == id)
                .Select(f => new { f.CountryCode, Name = f.Country!.Name, f.Coverage })
                .ToListAsync(cancellationToken))
            .OrderBy(f => f.Name, StringComparer.InvariantCulture)
            .Select(f => new ProviderCountryDetails(f.CountryCode, f.Name, f.Coverage.ToString()))
            .ToList();

        var ratings = (await db.ProviderRatings.AsNoTracking()
                .Where(f => f.ProviderId == id)
                .Select(f => new { f.Platform, f.Score, f.Scale, f.ReviewCount, f.SourceUrl, f.VerifiedOn })
                .ToListAsync(cancellationToken))
            .OrderBy(f => f.Platform)
            .Select(f => new ProviderRatingDetails(f.Platform.ToString(), f.Score, f.Scale, f.ReviewCount, f.SourceUrl, f.VerifiedOn))
            .ToList();

        var sources = await db.SourceItems.AsNoTracking()
            .Where(s => s.ProviderId == id)
            .OrderBy(s => s.Source.Name)
            .ThenBy(s => s.Url)
            .Select(s => new ProviderSourceDetails(s.Source.Name, s.Url))
            .ToListAsync(cancellationToken);

        var others = db.Providers.AsNoTracking().Where(p => p.Id != id && p.Slug != null);
        var alternatives = await (provider.BasePriceUsd is { } price
                ? others.Where(p => p.BasePriceUsd != null)
                    .OrderBy(p => Math.Abs(p.BasePriceUsd!.Value - price))
                    .ThenBy(p => p.Name)
                : others.Where(p => p.CountriesCovered != null)
                    .OrderByDescending(p => p.CountriesCovered)
                    .ThenBy(p => p.Name))
            .Take(MaxAlternatives)
            .Select(p => new ProviderAlternative(p.Slug!, p.Name, p.BasePriceUsd, p.CountriesCovered))
            .ToListAsync(cancellationToken);

        return new ProviderDetails(
            slug,
            provider.Name,
            provider.Website,
            provider.BasePriceUsd,
            provider.BasePriceUsd is null ? null : basePrice?.VerifiedOn,
            provider.BasePriceUsd is null ? null : basePrice?.SourceUrl,
            provider.CountriesCovered,
            provider.FoundedYear,
            provider.HeadquartersCountry,
            provider.HeadquartersCountryName,
            provider.EntityModel.ToString(),
            ServiceList(provider.Services),
            provider.OwnedEntities,
            provider.UpdatedAt,
            aliases,
            prices.ConvertAll(f => new ProviderPriceDetails(
                f.Service.ToString(), f.Plan, f.CountryCode, f.CountryName, f.Status.ToString(), f.AmountMinor, f.Currency, f.AmountUsdMinor,
                f.Period.ToString(), f.Billing.ToString(), f.IsStartingPrice, f.AsStated, f.SourceUrl, f.VerifiedOn)),
            terms,
            countries,
            ratings,
            sources,
            alternatives);
    }

    /// <summary>Flag names in enum declaration order, without <see cref="ProviderServices.None"/>.</summary>
    public static IReadOnlyList<string> ServiceList(ProviderServices services) =>
        Enum.GetValues<ProviderServices>()
            .Where(flag => flag != ProviderServices.None && services.HasFlag(flag))
            .Select(flag => flag.ToString())
            .ToArray();
}
