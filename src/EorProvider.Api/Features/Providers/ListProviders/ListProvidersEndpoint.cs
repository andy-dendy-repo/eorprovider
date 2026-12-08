using EorProvider.Api.Infrastructure.Database;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Providers.ListProviders;

/// <summary>GET /api/providers?sort=name|price|-price|countries</summary>
public static class ListProvidersEndpoint
{
    public static IEndpointRouteBuilder MapListProviders(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/providers", HandleAsync).WithName("ListProviders");
        return app;
    }

    private static async Task<Results<Ok<List<ProviderResponse>>, ValidationProblem>> HandleAsync(
        string? sort,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var ordered = ListProvidersSort.Apply(db.Providers.AsNoTracking(), sort);
        if (ordered is null)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["sort"] = ["Use one of: name, price, -price, countries."],
            });
        }

        var providers = await ordered
            .Select(p => new ProviderResponse(p.Id, p.Name, p.Website, p.BasePriceUsd, p.CountriesCovered))
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(providers);
    }
}
