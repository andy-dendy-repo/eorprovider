namespace EorProvider.Api.Features.Providers.GetProvider;

/// <summary>Everything known about one provider: the data sheet behind <c>/providers/{slug}</c> and GET /api/providers/{slug}.</summary>
/// <param name="BasePriceCheckedOn">Check date of the published global EOR price row the "from" price comes from, if any.</param>
/// <param name="BasePriceSourceUrl">Vendor page stating that price, if any.</param>
/// <param name="HeadquartersCountry">ISO 3166-1 alpha-2.</param>
/// <param name="HeadquartersCountryName">English name of <paramref name="HeadquartersCountry"/>.</param>
/// <param name="EntityModel">Entity model name, e.g. <c>OwnedEntities</c>.</param>
/// <param name="Services">Service slugs in display order, e.g. <c>["employer-of-record", "global-payroll"]</c>.</param>
/// <param name="Aliases">Other (normalized, lower-case) spellings used by sources; excludes the name itself.</param>
/// <param name="Sources">Directory listings matched to this provider.</param>
/// <param name="Alternatives">Up to 5 other providers: closest published price, else widest coverage.</param>
public sealed record ProviderDetails(
    string Slug,
    string Name,
    string? Website,
    int? BasePriceUsd,
    DateOnly? BasePriceCheckedOn,
    string? BasePriceSourceUrl,
    int? CountriesCovered,
    int? FoundedYear,
    string? HeadquartersCountry,
    string? HeadquartersCountryName,
    string EntityModel,
    IReadOnlyList<string> Services,
    int? OwnedEntities,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<string> Aliases,
    IReadOnlyList<ProviderPriceDetails> Prices,
    IReadOnlyList<ProviderTermDetails> Terms,
    IReadOnlyList<ProviderCountryDetails> Countries,
    IReadOnlyList<ProviderRatingDetails> Ratings,
    IReadOnlyList<ProviderSourceDetails> Sources,
    IReadOnlyList<ProviderAlternative> Alternatives);

/// <param name="Service">E.g. <c>Eor</c>.</param>
/// <param name="CountryCode">ISO alpha-2; null = global price.</param>
/// <param name="CountryName">English name of <paramref name="CountryCode"/>; null = global price.</param>
/// <param name="Status"><c>Published</c>, <c>QuoteOnly</c> or <c>NotDisclosed</c>.</param>
/// <param name="AmountMinor">Minor units of <paramref name="Currency"/> (59900 = 599.00).</param>
/// <param name="AmountUsdMinor">US cents, when known.</param>
/// <param name="Period"><c>PerEmployeeMonth</c>, <c>PerContractorMonth</c> or <c>PercentOfPayout</c>.</param>
/// <param name="Billing"><c>Unknown</c>, <c>Monthly</c> or <c>Annual</c>.</param>
public sealed record ProviderPriceDetails(
    string Service,
    string? Plan,
    string? CountryCode,
    string? CountryName,
    string Status,
    long? AmountMinor,
    string? Currency,
    long? AmountUsdMinor,
    string Period,
    string Billing,
    bool IsStartingPrice,
    string? AsStated,
    string? SourceUrl,
    DateOnly? VerifiedOn);

/// <param name="Kind">E.g. <c>Deposit</c>, <c>FxMarkup</c>.</param>
/// <param name="Status"><c>NotPublished</c>, <c>Charged</c>, <c>None</c>, <c>Offered</c> or <c>NotOffered</c>.</param>
public sealed record ProviderTermDetails(string Kind, string Status, string? Text, string? SourceUrl, DateOnly? VerifiedOn);

/// <param name="CountryCode">ISO alpha-2.</param>
/// <param name="Name">English country name.</param>
/// <param name="Coverage"><c>Unknown</c>, <c>OwnedEntity</c> or <c>Partner</c>.</param>
public sealed record ProviderCountryDetails(string CountryCode, string Name, string Coverage);

/// <param name="Platform"><c>G2</c>, <c>Trustpilot</c> or <c>Capterra</c>.</param>
public sealed record ProviderRatingDetails(
    string Platform, decimal Score, decimal Scale, int ReviewCount, string? SourceUrl, DateOnly? VerifiedOn);

/// <summary>A directory listing of this provider.</summary>
public sealed record ProviderSourceDetails(string SourceName, string Url);

public sealed record ProviderAlternative(string Slug, string Name, int? BasePriceUsd, int? CountriesCovered);
