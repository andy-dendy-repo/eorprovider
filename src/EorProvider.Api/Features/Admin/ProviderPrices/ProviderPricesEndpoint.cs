using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;

namespace EorProvider.Api.Features.Admin.ProviderPrices;

/// <summary>
/// POST /api/admin/providers/{id}/prices adds a price (201 + Location); PUT .../prices/{priceId} replaces one (200); DELETE
/// removes one (204). 404 for an unknown provider or a price of another provider; 400 for an invalid body (or a second price
/// with the same service, country and plan). Needs <c>X-Import-Key</c> (<see cref="AdminApi"/>).
/// </summary>
public static class ProviderPricesEndpoint
{
    public static IEndpointRouteBuilder MapProviderPrices(this IEndpointRouteBuilder app)
    {
        var group = app.MapAdminApi();
        group.MapPost("/providers/{id:int}/prices", AddAsync)
            .WithName("AdminAddProviderPrice")
            .WithJsonBody<ProviderPriceRequest>();
        group.MapPut("/providers/{id:int}/prices/{priceId:int}", ReplaceAsync)
            .WithName("AdminReplaceProviderPrice")
            .WithJsonBody<ProviderPriceRequest>();
        group.MapDelete("/providers/{id:int}/prices/{priceId:int}", DeleteAsync).WithName("AdminDeleteProviderPrice");
        return app;
    }

    private static Task<Results<Ok<ProviderPriceRow>, Created<ProviderPriceRow>, NotFound, ValidationProblem>> AddAsync(
        int id,
        HttpRequest httpRequest,
        AppDbContext db,
        [FromServices] IOutputCacheStore outputCache,
        [FromServices] TimeProvider clock,
        CancellationToken cancellationToken) =>
        SaveAsync(id, null, httpRequest, db, outputCache, clock, cancellationToken);

    private static Task<Results<Ok<ProviderPriceRow>, Created<ProviderPriceRow>, NotFound, ValidationProblem>> ReplaceAsync(
        int id,
        int priceId,
        HttpRequest httpRequest,
        AppDbContext db,
        [FromServices] IOutputCacheStore outputCache,
        [FromServices] TimeProvider clock,
        CancellationToken cancellationToken) =>
        SaveAsync(id, priceId, httpRequest, db, outputCache, clock, cancellationToken);

    private static async Task<Results<Ok<ProviderPriceRow>, Created<ProviderPriceRow>, NotFound, ValidationProblem>> SaveAsync(
        int id,
        int? priceId,
        HttpRequest httpRequest,
        AppDbContext db,
        IOutputCacheStore outputCache,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var (body, problem) = await AdminApi.ReadJsonAsync<ProviderPriceRequest>(httpRequest, cancellationToken);
        if (problem is not null)
        {
            return problem;
        }

        var result = await ProviderPricesHandler.SaveAsync(db, outputCache, id, priceId, body!, clock.GetUtcNow(), cancellationToken);
        return WriteResult.ToHttp(result, row => $"{AdminApi.Prefix}/providers/{id}/prices/{row.Id}");
    }

    private static async Task<Results<NoContent, NotFound>> DeleteAsync(
        int id,
        int priceId,
        AppDbContext db,
        [FromServices] IOutputCacheStore outputCache,
        [FromServices] TimeProvider clock,
        CancellationToken cancellationToken) =>
        await ProviderPricesHandler.DeleteAsync(db, outputCache, id, priceId, clock.GetUtcNow(), cancellationToken)
            ? TypedResults.NoContent()
            : TypedResults.NotFound();
}
