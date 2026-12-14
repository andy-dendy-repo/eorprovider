namespace EorProvider.Api.Features.Site.Dataset;

/// <summary>One provider in the open dataset (CSV row, JSON item). Missing values mean the provider does not publish them.</summary>
/// <param name="ProviderPageUrl">Absolute URL of the provider's page on this site; null when the provider has no slug.</param>
/// <param name="EorPriceFromUsdPerMonth">Lowest published EOR price, whole USD per employee per month.</param>
/// <param name="EntityModel">Entity model name, e.g. <c>OwnedEntities</c>.</param>
/// <param name="HeadquartersCountryCode">ISO 3166-1 alpha-2.</param>
/// <param name="Services">Service slugs in display order, e.g. <c>["employer-of-record", "global-payroll"]</c>.</param>
/// <param name="LastUpdated">UTC date the provider's data last changed.</param>
public sealed record DatasetRow(
    string? Slug,
    string Name,
    string? Website,
    string? ProviderPageUrl,
    int? EorPriceFromUsdPerMonth,
    int? CountriesCovered,
    int? OwnedEntities,
    string EntityModel,
    int? FoundedYear,
    string? HeadquartersCountryCode,
    string? HeadquartersCountryName,
    IReadOnlyList<string> Services,
    DateOnly LastUpdated);

/// <summary>The dataset rows in the editors' order, and the latest data change date (null when there are no providers).</summary>
public sealed record DatasetSnapshot(IReadOnlyList<DatasetRow> Rows, DateOnly? LastUpdated);
