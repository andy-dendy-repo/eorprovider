using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;

namespace EorProvider.Api.Features.Admin.ProviderRatings;

/// <summary>
/// A provider's ratings: <c>GET /api/admin/providers/{id}/ratings</c>, <c>PUT .../ratings/{platform}</c> (upsert; G2, Trustpilot
/// or Capterra, case-insensitive) and <c>DELETE .../ratings/{platform}</c> (204).
/// </summary>
public static class ProviderRatingsEndpoint
{
    public static IEndpointRouteBuilder MapProviderRatings(this IEndpointRouteBuilder app)
    {
        var group = app.MapAdminProviders("Admin: ratings");

        group.MapGet("/{id:int}/ratings", async (int id, AppDbContext db, CancellationToken cancellationToken) =>
                (await ProviderRatingsHandler.ListAsync(db, id, cancellationToken)).ToOkResult())
            .WithName("AdminListProviderRatings")
            .Produces<IReadOnlyList<RatingRow>>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapPut("/{id:int}/ratings/{platform}", async (
                int id,
                string platform,
                [FromBody] RatingInput? input,
                AppDbContext db,
                [FromServices] IOutputCacheStore outputCache,
                TimeProvider clock,
                CancellationToken cancellationToken) =>
                (await ProviderRatingsHandler.UpsertAsync(db, outputCache, clock, id, platform, input, cancellationToken)).ToOkResult())
            .WithName("AdminUpsertProviderRating")
            .Produces<RatingRow>()
            .Produces<HttpValidationProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound);

        group.MapDelete("/{id:int}/ratings/{platform}", async (
                int id,
                string platform,
                AppDbContext db,
                [FromServices] IOutputCacheStore outputCache,
                TimeProvider clock,
                CancellationToken cancellationToken) =>
                (await ProviderRatingsHandler.DeleteAsync(db, outputCache, clock, id, platform, cancellationToken)).ToNoContentResult())
            .WithName("AdminDeleteProviderRating")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound);

        return app;
    }
}
