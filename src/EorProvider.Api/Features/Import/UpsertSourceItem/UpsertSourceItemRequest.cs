namespace EorProvider.Api.Features.Import.UpsertSourceItem;

// Enum values arrive as names (case-insensitive) in plain strings, so an unknown value is a 400 ValidationProblem,
// not a JSON binding failure. UpsertSourceItemValidator checks them and rewrites them to their canonical names.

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
    string? HeadquartersCountry,
    string? EntityModel,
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
    string? CountryCode,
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
    string? CountryCode,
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
