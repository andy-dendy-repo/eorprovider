using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;

namespace EorProvider.IntegrationTests;

/// <summary>
/// Providers for the public pages and SEO files:
/// Alpha (alpha-eor, $399, 100 countries, US, owned entities, priced and checked 2026-10-15, deposit charged, updated 2026-11-01),
/// Beta (beta-eor, $599, 150 countries, updated 2026-11-20), Thin (thin-co, no price, no country count: noindex),
/// Legacy (no slug, $999: not linkable).
/// <see cref="Gamma"/> is opt-in: a third indexable EOR provider so the EOR service page passes the thin-page guard.
/// </summary>
public static class SiteSeed
{
    public static readonly DateTimeOffset AlphaUpdated = new(2026, 11, 1, 10, 0, 0, TimeSpan.Zero);
    public static readonly DateTimeOffset BetaUpdated = new(2026, 11, 20, 10, 0, 0, TimeSpan.Zero);

    public static void Providers(AppDbContext db)
    {
        ArgumentNullException.ThrowIfNull(db);
        db.Providers.AddRange(
            new Provider
            {
                Name = "Alpha EOR",
                Slug = "alpha-eor",
                Website = "https://alpha.example",
                BasePriceUsd = 399,
                CountriesCovered = 100,
                FoundedYear = 2012,
                HeadquartersCountry = "US",
                EntityModel = EntityModel.OwnedEntities,
                Services = [new() { ServiceId = ServiceSeed.Id("employer-of-record") }],
                UpdatedAt = AlphaUpdated,
                Aliases = [new ProviderAlias { Alias = "alpha global" }],
                Countries = [new ProviderCountry { CountryCode = "US", Coverage = CountryCoverage.OwnedEntity }],
                Prices =
                [
                    new ProviderPrice
                    {
                        Service = ServiceKind.Eor,
                        Status = PriceStatus.Published,
                        AmountMinor = 39900,
                        Currency = "USD",
                        AmountUsdMinor = 39900,
                        Period = PricePeriod.PerEmployeeMonth,
                        Billing = BillingCycle.Monthly,
                        IsStartingPrice = true,
                        SourceUrl = "https://alpha.example/pricing",
                        VerifiedOn = new DateOnly(2026, 10, 15),
                    },
                ],
                Terms = [new ProviderTerm { Kind = TermKind.Deposit, Status = TermStatus.Charged, Text = "One month of salary." }],
            },
            new Provider
            {
                Name = "Beta EOR",
                Slug = "beta-eor",
                BasePriceUsd = 599,
                CountriesCovered = 150,
                EntityModel = EntityModel.Partner,
                Services = [new() { ServiceId = ServiceSeed.Id("employer-of-record") }],
                UpdatedAt = BetaUpdated,
            },
            new Provider
            {
                Name = "Thin Co",
                Slug = "thin-co",
                Services = [new() { ServiceId = ServiceSeed.Id("employer-of-record") }],
                UpdatedAt = AlphaUpdated,
            },
            new Provider
            {
                Name = "Legacy EOR",
                BasePriceUsd = 999,
                Services = [new() { ServiceId = ServiceSeed.Id("employer-of-record") }],
                UpdatedAt = AlphaUpdated,
            });
    }

    /// <summary>
    /// Gamma (gamma-eor, no price, 60 countries, hybrid, updated 2026-11-01): indexable through its country count, so with Alpha and
    /// Beta the EOR service page has <see cref="ServicePages.MinIndexableProviders"/> indexable providers.
    /// </summary>
    public static void Gamma(AppDbContext db)
    {
        ArgumentNullException.ThrowIfNull(db);
        db.Providers.Add(new Provider
        {
            Name = "Gamma EOR",
            Slug = "gamma-eor",
            CountriesCovered = 60,
            EntityModel = EntityModel.Hybrid,
            Services = [new() { ServiceId = ServiceSeed.Id("employer-of-record") }],
            UpdatedAt = AlphaUpdated,
        });
    }
}
