using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;

namespace EorProvider.Api.Features.Admin.ProviderPrices;

/// <summary>
/// A provider's prices: <c>GET /api/admin/providers/{id}/prices</c>, <c>POST .../prices</c> (201), <c>PUT .../prices/{priceId}</c>
/// and <c>DELETE .../prices/{priceId}</c> (204).
/// </summary>
public static class ProviderPricesEndpoint
{
    public static IEndpointRouteBuilder MapProviderPrices(this IEndpointRouteBuilder app)
    {
        var group = app.MapAdminProviders("Admin: prices");

        group.MapGet("/{id:int}/prices", async (int id, AppDbContext db, CancellationToken cancellationToken) =>
                (await ProviderPricesHandler.ListAsync(db, id, cancellationToken)).ToOkResult())
            .WithName("AdminListProviderPrices")
            .Produces<IReadOnlyList<PriceRow>>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapPost("/{id:int}/prices", async (
                int id,
                [FromBody] PriceInput? input,
                AppDbContext db,
                [FromServices] IOutputCacheStore outputCache,
                TimeProvider clock,
                CancellationToken cancellationToken) =>
                (await ProviderPricesHandler.AddAsync(db, outputCache, clock, id, input, cancellationToken))
                    .ToCreatedResult(price => AdminApi.ProviderUrl(id, $"prices/{price.Id}")))
            .WithName("AdminAddProviderPrice")
            .Produces<PriceRow>(StatusCodes.Status201Created)
            .Produces<HttpValidationProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound);

        group.MapPut("/{id:int}/prices/{priceId:int}", async (
                int id,
                int priceId,
                [FromBody] PriceInput? input,
                AppDbContext db,
                [FromServices] IOutputCacheStore outputCache,
                TimeProvider clock,
                CancellationToken cancellationToken) =>
                (await ProviderPricesHandler.UpdateAsync(db, outputCache, clock, id, priceId, input, cancellationToken)).ToOkResult())
            .WithName("AdminUpdateProviderPrice")
            .Produces<PriceRow>()
            .Produces<HttpValidationProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound);

        group.MapDelete("/{id:int}/prices/{priceId:int}", async (
                int id,
                int priceId,
                AppDbContext db,
                [FromServices] IOutputCacheStore outputCache,
                TimeProvider clock,
                CancellationToken cancellationToken) =>
                (await ProviderPricesHandler.DeleteAsync(db, outputCache, clock, id, priceId, cancellationToken)).ToNoContentResult())
            .WithName("AdminDeleteProviderPrice")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound);

        return app;
    }
}
