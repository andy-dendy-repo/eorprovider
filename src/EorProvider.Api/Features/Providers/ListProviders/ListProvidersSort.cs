using System.Linq.Expressions;
using EorProvider.Api.Domain;

namespace EorProvider.Api.Features.Providers.ListProviders;

/// <summary>
/// Maps the public <c>sort</c> query value (<c>key</c> or <c>-key</c> for descending) to an ordering.
/// Unknown values return <see langword="null"/>.
/// </summary>
/// <remarks>
/// No sort means <see cref="Default"/> (most complete data first, see <see cref="Completeness"/>). Missing values sort last in
/// both directions. Ties are broken by name, then id.
/// </remarks>
public static class ListProvidersSort
{
    public const string Default = "-completeness";

    /// <summary>Whitelisted sort keys, in the order shown in error messages.</summary>
    public static IReadOnlyList<string> Keys { get; } = ["name", "price", "countries", "founded", "completeness"];

    /// <summary>
    /// Data completeness used by the <c>completeness</c> sort: the number of published facts. One point each for a base price
    /// (<see cref="Provider.BasePriceUsd"/>), countries covered, founding year, headquarters country, a known entity model
    /// (not <see cref="EntityModel.Unknown"/>) and an owned-entity count; plus one per term whose status is not
    /// <see cref="TermStatus.NotPublished"/>; plus one per rating. Translates to SQL (no client evaluation); never returned
    /// by the API.
    /// </summary>
    public static Expression<Func<Provider, int>> Completeness { get; } = p =>
        (p.BasePriceUsd != null ? 1 : 0)
        + (p.CountriesCovered != null ? 1 : 0)
        + (p.FoundedYear != null ? 1 : 0)
        + (p.HeadquartersCountry != null ? 1 : 0)
        + (p.EntityModel != EntityModel.Unknown ? 1 : 0)
        + (p.OwnedEntities != null ? 1 : 0)
        + p.Terms.Count(t => t.Status != TermStatus.NotPublished)
        + p.Ratings.Count;

    public static bool IsKnown(string? sort) => TryNormalize(sort, out _, out _);

    public static IOrderedQueryable<Provider>? Apply(IQueryable<Provider> providers, string? sort)
    {
        ArgumentNullException.ThrowIfNull(providers);
        if (!TryNormalize(sort, out var key, out var descending))
        {
            return null;
        }

        var ordered = key switch
        {
            "name" => descending ? providers.OrderByDescending(p => p.Name) : providers.OrderBy(p => p.Name),
            "price" => NullsLast(providers, p => p.BasePriceUsd, descending),
            "countries" => NullsLast(providers, p => p.CountriesCovered, descending),
            "founded" => NullsLast(providers, p => p.FoundedYear, descending),
            "completeness" => descending ? providers.OrderByDescending(Completeness) : providers.OrderBy(Completeness),
            _ => throw new InvalidOperationException($"Unhandled sort key '{key}'."),
        };

        return ordered.ThenBy(p => p.Name).ThenBy(p => p.Id);
    }

    private static bool TryNormalize(string? sort, out string key, out bool descending)
    {
        var value = sort?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(value))
        {
            value = Default;
        }

        descending = value[0] == '-';
        key = descending ? value[1..] : value;
        return Keys.Contains(key);
    }

    private static IOrderedQueryable<Provider> NullsLast(
        IQueryable<Provider> providers, Expression<Func<Provider, int?>> value, bool descending)
    {
        var isNull = Expression.Lambda<Func<Provider, bool>>(
            Expression.Equal(value.Body, Expression.Constant(null, typeof(int?))), value.Parameters);
        var nullsLast = providers.OrderBy(isNull);
        return descending ? nullsLast.ThenByDescending(value) : nullsLast.ThenBy(value);
    }
}
