using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Http.HttpResults;

namespace EorProvider.Api.Features.Providers.ListProviders;

/// <summary>
/// GET /api/providers: filter (q, country, ownedEntity, service, entityModel, minPrice, maxPrice, hasPrice, minCountries) and
/// page (page, pageSize). The order is fixed and set by the editors (<see cref="ProviderOrder.InEditorsOrder"/>); there is no sort
/// parameter, and a <c>sort</c> query value is ignored.
/// <c>ownedEntity=true</c> narrows <c>country</c> to owned-entity coverage; <c>false</c> is the same as leaving it out.
/// </summary>
public static class ListProvidersEndpoint
{
    public static IEndpointRouteBuilder MapListProviders(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/providers", HandleAsync)
            .WithName("ListProviders")
            .RequireRateLimiting(SiteRateLimits.PublicApiPolicy);
        return app;
    }

    private static async Task<Results<Ok<ProviderListResponse>, ValidationProblem>> HandleAsync(
        [AsParameters] ListProvidersRequest request,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var (filter, errors) = ListProvidersQuery.Parse(request);
        if (filter is null)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var response = await ListProvidersHandler.HandleAsync(db, filter, cancellationToken);
        return TypedResults.Ok(response);
    }
}
