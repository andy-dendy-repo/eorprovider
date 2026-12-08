using Dapper;
using EorProvider.Api.Infrastructure.Database;
using Microsoft.AspNetCore.Http.HttpResults;

namespace EorProvider.Api.Features.Providers.ListProviders;

/// <summary>GET /api/providers?sort=name|price|-price|countries</summary>
public static class ListProvidersEndpoint
{
    public static IEndpointRouteBuilder MapListProviders(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/providers", HandleAsync).WithName("ListProviders");
        return app;
    }

    private static async Task<Results<Ok<IReadOnlyList<ProviderResponse>>, ValidationProblem>> HandleAsync(
        string? sort,
        SqliteConnectionFactory connections,
        CancellationToken cancellationToken)
    {
        if (!ListProvidersSort.TryGetOrderBy(sort, out var orderBy))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["sort"] = ["Use one of: name, price, -price, countries."],
            });
        }

        var sql = $"""
            SELECT id                AS Id,
                   name              AS Name,
                   website           AS Website,
                   base_price_usd    AS BasePriceUsd,
                   countries_covered AS CountriesCovered
            FROM providers
            ORDER BY {orderBy}
            """;

        await using var connection = await connections.OpenAsync(cancellationToken);
        var rows = await connection.QueryAsync<ProviderResponse>(
            new CommandDefinition(sql, cancellationToken: cancellationToken));

        return TypedResults.Ok<IReadOnlyList<ProviderResponse>>([.. rows]);
    }
}
