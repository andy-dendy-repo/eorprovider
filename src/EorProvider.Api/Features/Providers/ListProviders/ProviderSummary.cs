namespace EorProvider.Api.Features.Providers.ListProviders;

/// <summary>One EOR provider row in the comparison table. Imported providers may lack most optional fields.</summary>
/// <param name="HeadquartersCountry">ISO 3166-1 alpha-2.</param>
/// <param name="HeadquartersCountryName">English name of <paramref name="HeadquartersCountry"/>.</param>
/// <param name="EntityModel">Name of the provider's entity model, e.g. <c>OwnedEntities</c>.</param>
/// <param name="Services">Service slugs in display order, e.g. <c>["employer-of-record", "global-payroll"]</c>.</param>
/// <param name="SourceCount">Number of imported source items matched to this provider.</param>
public sealed record ProviderSummary(
    int Id,
    string? Slug,
    string Name,
    string? Website,
    int? BasePriceUsd,
    int? CountriesCovered,
    int? FoundedYear,
    string? HeadquartersCountry,
    string? HeadquartersCountryName,
    string EntityModel,
    IReadOnlyList<string> Services,
    int? OwnedEntities,
    int SourceCount,
    DateTimeOffset UpdatedAt);
