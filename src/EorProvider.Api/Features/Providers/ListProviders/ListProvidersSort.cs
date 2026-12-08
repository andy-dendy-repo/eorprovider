using System.Diagnostics.CodeAnalysis;

namespace EorProvider.Api.Features.Providers.ListProviders;

/// <summary>Maps the public <c>sort</c> query value to a whitelisted ORDER BY clause (never user text in SQL).</summary>
public static class ListProvidersSort
{
    public static bool TryGetOrderBy(string? sort, [NotNullWhen(true)] out string? orderBy)
    {
        orderBy = sort?.Trim().ToLowerInvariant() switch
        {
            null or "" or "name" => "name ASC",
            "price" => "base_price_usd ASC, name ASC",
            "-price" => "base_price_usd DESC, name ASC",
            "countries" => "countries_covered DESC, name ASC",
            _ => null,
        };
        return orderBy is not null;
    }
}
