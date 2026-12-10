using System.Globalization;
using System.Text.RegularExpressions;
using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;

namespace EorProvider.Api.Features.Providers.ListProviders;

/// <summary>
/// Pure parsing of the list query string into a <see cref="ListProvidersFilter"/>, and its translation into whitelisted
/// LINQ predicates. Errors are keyed by query parameter name.
/// </summary>
public static partial class ListProvidersQuery
{
    public const int MaxTextLength = 100;
    public const int MaxCountries = 10;
    public const int DefaultPageSize = 50;
    public const int MaxPageSize = 200;

    private static readonly string[] EntityModelNames = Enum.GetNames<EntityModel>();

    public static (ListProvidersFilter? Filter, Dictionary<string, string[]> Errors) Parse(ListProvidersRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var errors = new Dictionary<string, string[]>();

        var text = ParseText(request.Q, errors);
        var countries = ParseCountries(request.Country, errors);
        var ownedEntity = ParseBool(request.OwnedEntity, "ownedEntity", errors);
        if (ownedEntity is not null && countries.Count == 0 && !errors.ContainsKey("country"))
        {
            errors["ownedEntity"] = ["Use ownedEntity together with country."];
        }

        var services = ParseServices(request.Service, errors);
        var entityModels = ParseEntityModels(request.EntityModel, errors);
        var minPrice = ParseInt(request.MinPrice, "minPrice", 0, int.MaxValue, errors);
        var maxPrice = ParseInt(request.MaxPrice, "maxPrice", 0, int.MaxValue, errors);
        if (minPrice > maxPrice)
        {
            errors["minPrice"] = ["minPrice must be less than or equal to maxPrice."];
        }

        var hasPrice = ParseBool(request.HasPrice, "hasPrice", errors);
        var minCountries = ParseInt(request.MinCountries, "minCountries", 0, int.MaxValue, errors);

        var page = ParseInt(request.Page, "page", 1, int.MaxValue, errors) ?? 1;
        var pageSize = ParseInt(request.PageSize, "pageSize", 1, MaxPageSize, errors) ?? DefaultPageSize;

        if (errors.Count > 0)
        {
            return (null, errors);
        }

        var filter = new ListProvidersFilter(
            text, countries, ownedEntity == true, services, entityModels, minPrice, maxPrice, hasPrice, minCountries, page, pageSize);
        return (filter, errors);
    }

    /// <summary>
    /// The only public order: <see cref="Provider.SortOrder"/> ascending (set by the editors in the admin; null last), then name,
    /// then id. Not user-selectable; providers cannot pay for placement.
    /// </summary>
    public static IOrderedQueryable<Provider> Order(IQueryable<Provider> providers)
    {
        ArgumentNullException.ThrowIfNull(providers);
        return providers
            .OrderBy(p => p.SortOrder == null)
            .ThenBy(p => p.SortOrder)
            .ThenBy(p => p.Name)
            .ThenBy(p => p.Id);
    }

    /// <summary>Applies the filter predicates (not ordering or paging). Every predicate is a fixed expression; values are parameters.</summary>
    public static IQueryable<Provider> Apply(IQueryable<Provider> providers, ListProvidersFilter filter)
    {
        ArgumentNullException.ThrowIfNull(providers);
        ArgumentNullException.ThrowIfNull(filter);

        if (filter.Text is { } text)
        {
            // ToLower() is translated to SQLite lower() (ASCII only); the culture overloads are not translatable.
#pragma warning disable CA1304, CA1311, CA1862
            providers = providers.Where(p => p.Name.ToLower().Contains(text) || p.Aliases.Any(a => a.Alias.Contains(text)));
#pragma warning restore CA1304, CA1311, CA1862
        }

        foreach (var code in filter.Countries)
        {
            providers = filter.OwnedEntity
                ? providers.Where(p => p.Countries.Any(c => c.CountryCode == code && c.Coverage == CountryCoverage.OwnedEntity))
                : providers.Where(p => p.Countries.Any(c => c.CountryCode == code));
        }

        foreach (var slug in filter.Services)
        {
            var serviceId = ServiceSeed.Id(slug);
            providers = providers.Where(p => p.Services.Any(ps => ps.ServiceId == serviceId));
        }

        if (filter.EntityModels.Count > 0)
        {
            var models = filter.EntityModels;
            providers = providers.Where(p => models.Contains(p.EntityModel));
        }

        if (filter.MinPrice is { } minPrice)
        {
            providers = providers.Where(p => p.BasePriceUsd != null && p.BasePriceUsd >= minPrice);
        }

        if (filter.MaxPrice is { } maxPrice)
        {
            providers = providers.Where(p => p.BasePriceUsd != null && p.BasePriceUsd <= maxPrice);
        }

        if (filter.HasPrice is { } hasPrice)
        {
            providers = hasPrice
                ? providers.Where(p => p.BasePriceUsd != null)
                : providers.Where(p => p.BasePriceUsd == null);
        }

        if (filter.MinCountries is { } minCountries)
        {
            providers = providers.Where(p => p.CountriesCovered != null && p.CountriesCovered >= minCountries);
        }

        return providers;
    }

    private static string? ParseText(string? value, Dictionary<string, string[]> errors)
    {
        if (Blank(value))
        {
            return null;
        }

        var text = Whitespace().Replace(value!.Trim(), " ").ToLowerInvariant();
        if (text.Length > MaxTextLength)
        {
            errors["q"] = [$"Use at most {MaxTextLength} characters."];
            return null;
        }

        return text;
    }

    private static List<string> ParseCountries(string? value, Dictionary<string, string[]> errors)
    {
        var codes = new List<string>();
        foreach (var item in Items(value))
        {
            if (item.Length != 2 || !char.IsAsciiLetter(item[0]) || !char.IsAsciiLetter(item[1]))
            {
                errors["country"] = ["Use ISO 3166-1 alpha-2 codes separated by commas, e.g. US,DE."];
                return [];
            }

            var code = item.ToUpperInvariant();
            if (!codes.Contains(code))
            {
                codes.Add(code);
            }
        }

        if (codes.Count > MaxCountries)
        {
            errors["country"] = [$"Use at most {MaxCountries} countries."];
            return [];
        }

        return codes;
    }

    /// <summary>
    /// Seeded service slugs (or legacy flag names such as <c>GlobalPayroll</c>), case-insensitive, de-duplicated, in input order.
    /// Repeated <c>service</c> keys arrive here joined with commas.
    /// </summary>
    public static List<string> ParseServices(string? value, Dictionary<string, string[]> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        var slugs = new List<string>();
        foreach (var item in Items(value))
        {
            if (ServiceSeed.Resolve(item) is not { } slug)
            {
                errors["service"] = [$"Use one or more of: {string.Join(", ", ServiceSeed.Slugs)}."];
                return [];
            }

            if (!slugs.Contains(slug))
            {
                slugs.Add(slug);
            }
        }

        return slugs;
    }

    private static List<EntityModel> ParseEntityModels(string? value, Dictionary<string, string[]> errors)
    {
        var models = new List<EntityModel>();
        foreach (var item in Items(value))
        {
            if (!TryParseEnum<EntityModel>(item, out var model))
            {
                errors["entityModel"] = [$"Use one or more of: {string.Join(", ", EntityModelNames)}."];
                return [];
            }

            if (!models.Contains(model))
            {
                models.Add(model);
            }
        }

        return models;
    }

    private static bool? ParseBool(string? value, string name, Dictionary<string, string[]> errors)
    {
        if (Blank(value))
        {
            return null;
        }

        if (bool.TryParse(value!.Trim(), out var result))
        {
            return result;
        }

        errors[name] = ["Use true or false."];
        return null;
    }

    private static int? ParseInt(string? value, string name, int min, int max, Dictionary<string, string[]> errors)
    {
        if (Blank(value))
        {
            return null;
        }

        if (int.TryParse(value!.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var result)
            && result >= min && result <= max)
        {
            return result;
        }

        errors[name] = [max == int.MaxValue ? $"Use a whole number >= {min}." : $"Use a whole number from {min} to {max}."];
        return null;
    }

    /// <summary>Enum by name only (case-insensitive): numbers and undefined names are rejected.</summary>
    private static bool TryParseEnum<TEnum>(string value, out TEnum result)
        where TEnum : struct, Enum
    {
        result = default;
        return char.IsAsciiLetter(value[0])
            && Enum.TryParse(value, ignoreCase: true, out result)
            && Enum.IsDefined(result);
    }

    /// <summary>Comma list items, trimmed; empty items are skipped.</summary>
    private static string[] Items(string? value) =>
        Blank(value) ? [] : value!.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    private static bool Blank(string? value) => string.IsNullOrWhiteSpace(value);

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
