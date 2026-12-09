using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;

namespace EorProvider.Api.Features.Import.UpsertSourceItem;

/// <summary>
/// Validates an upsert request and returns its normalized form (strings trimmed, empty → null, codes upper-case,
/// enum names canonical, services as seeded slugs, country codes and names resolved to alpha-2 codes, aliases and services de-duplicated).
/// The handler only ever sees normalized requests.
/// </summary>
public static class UpsertSourceItemValidator
{
    public const string UnknownCountry = "Unknown country. Use an ISO 3166-1 code or English name.";

    public static (UpsertSourceItemRequest? Normalized, Dictionary<string, string[]> Errors) Validate(
        UpsertSourceItemRequest? request, CountryResolver countries)
    {
        ArgumentNullException.ThrowIfNull(countries);
        var errors = new Errors();
        if (request is null)
        {
            errors.Add("body", "A JSON body is required.");
            return (null, errors.Result);
        }

        var source = NormalizeSource(request.Source, errors);
        var url = Url(request.Url, "url", FieldLengths.Url, required: true, errors);
        var externalId = Text(request.ExternalId, "externalId", FieldLengths.ExternalId, required: false, errors);
        var type = EnumName<SourceItemType>(request.Type, "type", required: true, errors);
        var provider = NormalizeProvider(request.Provider, countries, errors);

        return errors.Any
            ? (null, errors.Result)
            : (new UpsertSourceItemRequest(source, url, externalId, type, provider), errors.Result);
    }

    /// <summary>Parses an enum by name (case-insensitive). Numbers, combinations and undefined names are rejected.</summary>
    public static bool TryParseEnum<TEnum>(string? value, out TEnum result)
        where TEnum : struct, Enum
    {
        result = default;
        var trimmed = value?.Trim();
        return !string.IsNullOrEmpty(trimmed)
            && char.IsAsciiLetter(trimmed[0])
            && !trimmed.Contains(',', StringComparison.Ordinal)
            && Enum.TryParse(trimmed, ignoreCase: true, out result)
            && Enum.IsDefined(result);
    }

    private static SourceRequest? NormalizeSource(SourceRequest? source, Errors errors)
    {
        if (source is null)
        {
            errors.Add("source", "Required.");
            return null;
        }

        return new SourceRequest(
            Text(source.Key, "source.key", FieldLengths.SourceKey, required: true, errors),
            Text(source.Name, "source.name", FieldLengths.Name, required: true, errors),
            Url(source.BaseUrl, "source.baseUrl", FieldLengths.Url, required: true, errors),
            EnumName<SourceFormat>(source.Format, "source.format", required: true, errors),
            Text(source.License, "source.license", FieldLengths.License, required: false, errors));
    }

    private static ProviderRequest? NormalizeProvider(ProviderRequest? provider, CountryResolver countries, Errors errors)
    {
        if (provider is null)
        {
            errors.Add("provider", "Required.");
            return null;
        }

        var name = Text(provider.Name, "provider.name", FieldLengths.Name, required: true, errors);

        var aliases = new List<string>();
        for (var i = 0; i < (provider.Aliases?.Count ?? 0); i++)
        {
            var alias = Text(provider.Aliases![i], $"provider.aliases[{i}]", FieldLengths.Name, required: true, errors);
            if (alias is not null && !aliases.Exists(a => AliasNormalizer.Normalize(a) == AliasNormalizer.Normalize(alias)))
            {
                aliases.Add(alias);
            }
        }

        var foundedYear = provider.FoundedYear;
        if (foundedYear is < 1800 || foundedYear > DateTime.UtcNow.Year + 1)
        {
            errors.Add("provider.foundedYear", "Must be a plausible year.");
        }

        var services = new List<string>();
        for (var i = 0; i < (provider.Services?.Count ?? 0); i++)
        {
            var path = $"provider.services[{i}]";
            var value = provider.Services![i];
            if (string.IsNullOrWhiteSpace(value))
            {
                errors.Add(path, "Required.");
            }
            else if (ServiceSeed.Resolve(value) is not { } service)
            {
                errors.Add(path, $"Use one of: {string.Join(", ", ServiceSeed.Slugs)} (old names such as GlobalPayroll are also accepted).");
            }
            else if (!services.Contains(service))
            {
                services.Add(service);
            }
        }

        NonNegative(provider.CountriesCovered, "provider.countriesCovered", errors);
        NonNegative(provider.OwnedEntities, "provider.ownedEntities", errors);

        return new ProviderRequest(
            name,
            aliases,
            Url(provider.Website, "provider.website", FieldLengths.Website, required: false, errors),
            foundedYear,
            Country(provider.HeadquartersCountry, "provider.headquartersCountry", required: false, countries, errors),
            EnumName<EntityModel>(provider.EntityModel, "provider.entityModel", required: false, errors),
            services,
            provider.CountriesCovered,
            provider.OwnedEntities,
            NormalizeList(
                provider.Prices, "provider.prices", (p, path, e) => NormalizePrice(p, path, countries, e), p => (p.Service, p.CountryCode, p.Plan), errors),
            NormalizeList(provider.Terms, "provider.terms", NormalizeTerm, t => t.Kind, errors),
            NormalizeList(
                provider.Countries, "provider.countries", (c, path, e) => NormalizeCountry(c, path, countries, e), c => c.CountryCode, errors),
            NormalizeList(provider.Ratings, "provider.ratings", NormalizeRating, r => r.Platform, errors));
    }

    private static PriceRequest NormalizePrice(PriceRequest price, string path, CountryResolver countries, Errors errors)
    {
        NonNegative(price.AmountMinor, $"{path}.amountMinor", errors);
        NonNegative(price.AmountUsdMinor, $"{path}.amountUsdMinor", errors);
        return new PriceRequest(
            EnumName<ServiceKind>(price.Service, $"{path}.service", required: true, errors),
            Text(price.Plan, $"{path}.plan", FieldLengths.Plan, required: false, errors),
            Country(price.CountryCode, $"{path}.countryCode", required: false, countries, errors),
            EnumName<PriceStatus>(price.Status, $"{path}.status", required: true, errors),
            price.AmountMinor,
            Code(price.Currency, $"{path}.currency", FieldLengths.Currency, required: false, errors),
            price.AmountUsdMinor,
            EnumName<PricePeriod>(price.Period, $"{path}.period", required: false, errors) ?? nameof(PricePeriod.PerEmployeeMonth),
            EnumName<BillingCycle>(price.Billing, $"{path}.billing", required: false, errors) ?? nameof(BillingCycle.Unknown),
            price.IsStartingPrice,
            Text(price.AsStated, $"{path}.asStated", FieldLengths.AsStated, required: false, errors),
            Url(price.SourceUrl, $"{path}.sourceUrl", FieldLengths.Url, required: false, errors),
            price.VerifiedOn);
    }

    private static TermRequest NormalizeTerm(TermRequest term, string path, Errors errors) => new(
        EnumName<TermKind>(term.Kind, $"{path}.kind", required: true, errors),
        EnumName<TermStatus>(term.Status, $"{path}.status", required: true, errors),
        Text(term.Text, $"{path}.text", FieldLengths.TermText, required: false, errors),
        Url(term.SourceUrl, $"{path}.sourceUrl", FieldLengths.Url, required: false, errors),
        term.VerifiedOn);

    private static CountryRequest NormalizeCountry(CountryRequest country, string path, CountryResolver countries, Errors errors) => new(
        Country(country.CountryCode, $"{path}.countryCode", required: true, countries, errors),
        EnumName<CountryCoverage>(country.Coverage, $"{path}.coverage", required: false, errors) ?? nameof(CountryCoverage.Unknown),
        Text(country.LegalEntityName, $"{path}.legalEntityName", FieldLengths.LegalEntityName, required: false, errors),
        Url(country.SourceUrl, $"{path}.sourceUrl", FieldLengths.Url, required: false, errors),
        country.VerifiedOn);

    private static RatingRequest NormalizeRating(RatingRequest rating, string path, Errors errors)
    {
        var scale = rating.Scale ?? 5;
        if (scale <= 0)
        {
            errors.Add($"{path}.scale", "Must be greater than 0.");
        }

        if (rating.Score is null)
        {
            errors.Add($"{path}.score", "Required.");
        }
        else if (rating.Score < 0 || rating.Score > scale)
        {
            errors.Add($"{path}.score", "Must be between 0 and the scale.");
        }

        NonNegative(rating.ReviewCount, $"{path}.reviewCount", errors);
        return new RatingRequest(
            EnumName<RatingPlatform>(rating.Platform, $"{path}.platform", required: true, errors),
            rating.Score,
            scale,
            rating.ReviewCount ?? 0,
            Url(rating.SourceUrl, $"{path}.sourceUrl", FieldLengths.Url, required: false, errors),
            rating.VerifiedOn);
    }

    /// <summary>Normalizes each item and rejects two items with the same natural key.</summary>
    private static List<T> NormalizeList<T, TKey>(
        IReadOnlyList<T?>? items, string path, Func<T, string, Errors, T> normalize, Func<T, TKey> naturalKey, Errors errors)
        where T : class
    {
        var result = new List<T>();
        var seen = new HashSet<TKey>();
        for (var i = 0; i < (items?.Count ?? 0); i++)
        {
            var itemPath = $"{path}[{i}]";
            if (items![i] is not { } item)
            {
                errors.Add(itemPath, "Must not be null.");
                continue;
            }

            var normalized = normalize(item, itemPath, errors);
            if (!seen.Add(naturalKey(normalized)))
            {
                errors.Add(itemPath, "Duplicate of an earlier item with the same key.");
            }

            result.Add(normalized);
        }

        return result;
    }

    private static string? Text(string? value, string path, int maxLength, bool required, Errors errors)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            if (required)
            {
                errors.Add(path, "Required.");
            }

            return null;
        }

        if (trimmed.Length > maxLength)
        {
            errors.Add(path, $"At most {maxLength} characters.");
        }

        return trimmed;
    }

    private static string? Url(string? value, string path, int maxLength, bool required, Errors errors)
    {
        var text = Text(value, path, maxLength, required, errors);
        if (text is not null
            && !(Uri.TryCreate(text, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)))
        {
            errors.Add(path, "Must be an absolute http or https URL.");
        }

        return text;
    }

    /// <summary>
    /// Country as an alpha-2 or alpha-3 code or an English name, returned as the alpha-2 code. Unresolved values are an error
    /// and returned trimmed (the request is rejected anyway).
    /// </summary>
    private static string? Country(string? value, string path, bool required, CountryResolver countries, Errors errors)
    {
        var text = Text(value, path, FieldLengths.CountryName, required, errors);
        if (text is null || text.Length > FieldLengths.CountryName)
        {
            return text;
        }

        var code = countries.Resolve(text);
        if (code is null)
        {
            errors.Add(path, UnknownCountry);
        }

        return code ?? text;
    }

    /// <summary>Currency code: exactly <paramref name="length"/> ASCII letters, returned upper-case.</summary>
    private static string? Code(string? value, string path, int length, bool required, Errors errors)
    {
        var text = Text(value, path, length, required, errors)?.ToUpperInvariant();
        if (text is not null && (text.Length != length || !text.All(char.IsAsciiLetterUpper)))
        {
            errors.Add(path, $"Must be {length} letters.");
        }

        return text;
    }

    private static string? EnumName<TEnum>(string? value, string path, bool required, Errors errors)
        where TEnum : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            if (required)
            {
                errors.Add(path, "Required.");
            }

            return null;
        }

        if (TryParseEnum<TEnum>(value, out var parsed))
        {
            return parsed.ToString();
        }

        errors.Add(path, $"Use one of: {string.Join(", ", Enum.GetNames<TEnum>())}.");
        return null;
    }

    private static void NonNegative(long? value, string path, Errors errors)
    {
        if (value < 0)
        {
            errors.Add(path, "Must not be negative.");
        }
    }

    private sealed class Errors
    {
        private readonly Dictionary<string, List<string>> _errors = [];

        public bool Any => _errors.Count > 0;

        public Dictionary<string, string[]> Result => _errors.ToDictionary(e => e.Key, e => e.Value.ToArray());

        public void Add(string path, string message)
        {
            if (!_errors.TryGetValue(path, out var messages))
            {
                _errors[path] = messages = [];
            }

            messages.Add(message);
        }
    }
}
