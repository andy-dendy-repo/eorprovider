using System.ComponentModel;

namespace EorProvider.Api.Features.Import.UpsertSourceItem;

// Enum values arrive as names (case-insensitive) in plain strings, so an unknown value is a 400 ValidationProblem,
// not a JSON binding failure. UpsertSourceItemValidator checks them and rewrites them to their canonical names.
// Countries likewise arrive as an ISO 3166-1 alpha-2/alpha-3 code or an English name and are rewritten to the alpha-2 code.

/// <summary>Body of <c>PUT /api/import/items</c>: one source item and the provider data it states.</summary>
public sealed record UpsertSourceItemRequest(
    SourceRequest? Source,
    string? Url,
    string? ExternalId,
    string? Type,
    ProviderRequest? Provider);

public sealed record SourceRequest(
    string? Key,
    string? Name,
    string? BaseUrl,
    string? Format,
    string? License);

/// <summary>The provider payload; this is what the content hash covers.</summary>
public sealed record ProviderRequest(
    string? Name,
    IReadOnlyList<string>? Aliases,
    string? Website,
    int? FoundedYear,
    [property: Description(CountryField.Description)] string? HeadquartersCountry,
    string? EntityModel,
    [property: Description("Service slugs, e.g. [\"employer-of-record\", \"global-payroll\"]; old names such as GlobalPayroll or eor are accepted. Merged with the provider's services.")]
    IReadOnlyList<string>? Services,
    int? CountriesCovered,
    int? OwnedEntities,
    IReadOnlyList<PriceRequest>? Prices,
    IReadOnlyList<TermRequest>? Terms,
    IReadOnlyList<CountryRequest>? Countries,
    IReadOnlyList<RatingRequest>? Ratings);

public sealed record PriceRequest(
    string? Service,
    string? Plan,
    [property: Description(CountryField.Description + " Omit for the global price.")] string? CountryCode,
    string? Status,
    long? AmountMinor,
    string? Currency,
    long? AmountUsdMinor,
    string? Period,
    string? Billing,
    bool IsStartingPrice,
    string? AsStated,
    string? SourceUrl,
    DateOnly? VerifiedOn);

public sealed record TermRequest(
    string? Kind,
    string? Status,
    string? Text,
    string? SourceUrl,
    DateOnly? VerifiedOn);

public sealed record CountryRequest(
    [property: Description(CountryField.Description)] string? CountryCode,
    string? Coverage,
    string? LegalEntityName,
    string? SourceUrl,
    DateOnly? VerifiedOn);

public sealed record RatingRequest(
    string? Platform,
    decimal? Score,
    decimal? Scale,
    int? ReviewCount,
    string? SourceUrl,
    DateOnly? VerifiedOn);

internal static class CountryField
{
    public const string Description =
        "Country as an ISO 3166-1 alpha-2 or alpha-3 code or an English name (e.g. \"DE\", \"DEU\", \"Germany\"); "
        + "stored as the alpha-2 code. Unknown countries are rejected with 400.";
}
