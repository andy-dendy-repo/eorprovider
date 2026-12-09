namespace EorProvider.Api.Features.Providers.ListProviders;

/// <summary>One page of <c>search_eor_providers</c> results. <paramref name="Total"/> counts every matching provider.</summary>
public sealed record ProviderSearchResult(int Total, int Page, int PageSize, IReadOnlyList<ProviderSearchItem> Items);

/// <summary>One provider in <c>search_eor_providers</c> results; null values are not published by the provider.</summary>
/// <param name="Slug">Pass to <c>get_eor_provider</c>; null for providers without a page yet.</param>
/// <param name="PageUrl">The provider's page on EOR Provider; cite it. Null when <paramref name="Slug"/> is null.</param>
/// <param name="BasePriceUsd">Lowest published global EOR price, USD per employee per month.</param>
/// <param name="HeadquartersCountry">ISO 3166-1 alpha-2.</param>
/// <param name="EntityModel">E.g. <c>OwnedEntities</c>, <c>Partner</c>.</param>
/// <param name="Services">Service slugs, e.g. <c>["employer-of-record", "global-payroll"]</c>.</param>
/// <param name="OwnedEntities">Number of countries where the provider has its own legal entity.</param>
/// <param name="SourceCount">Number of public directory listings matched to the provider.</param>
public sealed record ProviderSearchItem(
    string? Slug,
    string Name,
    string? PageUrl,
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
