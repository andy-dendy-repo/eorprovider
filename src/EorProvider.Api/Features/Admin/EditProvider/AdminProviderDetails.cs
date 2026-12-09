namespace EorProvider.Api.Features.Admin.EditProvider;

/// <summary>
/// A provider as the admin API returns it. Enum values are kebab-case strings. <c>manual</c> facts were entered by hand (admin
/// page or API) and are never overwritten by imports; the others come from an import and may be replaced by the next one.
/// </summary>
public sealed record AdminProviderDetails(
    int Id,
    string? Slug,
    string Name,
    string? Website,
    int? BasePriceUsd,
    int? CountriesCovered,
    int? FoundedYear,
    string? HeadquartersCountry,
    string EntityModel,
    int? OwnedEntities,
    IReadOnlyList<string> Services,
    bool IsVisible,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<AdminCountryFact> Countries,
    IReadOnlyList<AdminPriceFact> Prices,
    IReadOnlyList<AdminTermFact> Terms,
    IReadOnlyList<AdminRatingFact> Ratings,
    IReadOnlyList<AdminAlias> Aliases,
    IReadOnlyList<AdminSource> Sources);

public sealed record AdminCountryFact(
    int Id, string CountryCode, string CountryName, string Coverage, string? LegalEntityName, string? SourceUrl, DateOnly? VerifiedOn, bool Manual);

/// <summary>A price; <c>amount</c> and <c>amountUsd</c> are major units (599.00), <c>countryCode</c> null = global price.</summary>
public sealed record AdminPriceFact(
    int Id,
    string Service,
    string? Plan,
    string? CountryCode,
    string Status,
    decimal? Amount,
    string? Currency,
    decimal? AmountUsd,
    string Period,
    string Billing,
    bool IsStartingPrice,
    string? AsStated,
    string? SourceUrl,
    DateOnly? VerifiedOn,
    bool Manual);

public sealed record AdminTermFact(
    int Id, string Kind, string Status, string? Text, string? SourceUrl, DateOnly? VerifiedOn, bool Manual);

public sealed record AdminRatingFact(
    int Id, string Platform, decimal Score, decimal Scale, int ReviewCount, string? SourceUrl, DateOnly? VerifiedOn, bool Manual);

public sealed record AdminAlias(int Id, string Alias);

/// <summary>A directory page the provider was imported from (read-only); <c>lastSeenAt</c> is the last import of that page.</summary>
public sealed record AdminSource(string SourceKey, string Url, DateTimeOffset LastSeenAt);

/// <summary>
/// Body of <c>POST /api/admin/providers</c> and <c>PUT /api/admin/providers/{id}</c>: the provider's core fields and services
/// (slugs). PUT replaces them all, so send every field (omitted = cleared). Facts and visibility have their own endpoints.
/// </summary>
public sealed record SaveProviderRequest(
    string? Name,
    string? Slug,
    string? Website,
    [property: System.ComponentModel.Description("EOR from: whole USD per employee per month. The next import may recompute it from the prices.")]
    int? BasePriceUsd,
    int? CountriesCovered,
    int? FoundedYear,
    [property: System.ComponentModel.Description("ISO 3166-1 alpha-2, e.g. DE.")]
    string? HeadquartersCountry,
    [property: System.ComponentModel.Description("unknown, owned-entities, partner, hybrid or aggregator (default unknown).")]
    string? EntityModel,
    [property: System.ComponentModel.Description("Service slugs, e.g. employer-of-record, global-payroll.")]
    IReadOnlyList<string>? Services,
    int? OwnedEntities);
