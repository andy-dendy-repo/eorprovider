using EorProvider.Api.Infrastructure.Database.Entities;

namespace EorProvider.Api.Features.Providers.ListProviders;

/// <summary>Maps the public <c>sort</c> query value to an ordering. Unknown values return <see langword="null"/>.</summary>
public static class ListProvidersSort
{
    public static IOrderedQueryable<Provider>? Apply(IQueryable<Provider> providers, string? sort) =>
        sort?.Trim().ToLowerInvariant() switch
        {
            null or "" or "name" => providers.OrderBy(p => p.Name),
            "price" => providers.OrderBy(p => p.BasePriceUsd).ThenBy(p => p.Name),
            "-price" => providers.OrderByDescending(p => p.BasePriceUsd).ThenBy(p => p.Name),
            "countries" => providers.OrderByDescending(p => p.CountriesCovered).ThenBy(p => p.Name),
            _ => null,
        };
}
