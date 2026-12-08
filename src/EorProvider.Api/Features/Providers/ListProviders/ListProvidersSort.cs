using System.Linq.Expressions;
using EorProvider.Api.Infrastructure.Database.Entities;

namespace EorProvider.Api.Features.Providers.ListProviders;

/// <summary>
/// Maps the public <c>sort</c> query value (<c>key</c> or <c>-key</c> for descending) to an ordering.
/// Unknown values return <see langword="null"/>.
/// </summary>
/// <remarks>Missing values sort last in both directions. Ties are broken by name, then id.</remarks>
public static class ListProvidersSort
{
    public const string Default = "name";

    /// <summary>Whitelisted sort keys, in the order shown in error messages.</summary>
    public static IReadOnlyList<string> Keys { get; } = ["name", "price", "countries", "founded", "sources"];

    public static bool IsKnown(string? sort) => TryNormalize(sort, out _, out _);

    /// <param name="sourceItems">Source items used for the <c>sources</c> sort (count per provider).</param>
    public static IOrderedQueryable<Provider>? Apply(
        IQueryable<Provider> providers, string? sort, IQueryable<SourceItem> sourceItems)
    {
        ArgumentNullException.ThrowIfNull(providers);
        ArgumentNullException.ThrowIfNull(sourceItems);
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
            "sources" => descending
                ? providers.OrderByDescending(p => sourceItems.Count(s => s.ProviderId == p.Id))
                : providers.OrderBy(p => sourceItems.Count(s => s.ProviderId == p.Id)),
            _ => throw new InvalidOperationException($"Unhandled sort key '{key}'."),
        };

        return ordered.ThenBy(p => p.Name).ThenBy(p => p.Id);
    }

    private static bool TryNormalize(string? sort, out string key, out bool descending)
    {
        var value = sort?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(value))
        {
            (key, descending) = (Default, false);
            return true;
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
