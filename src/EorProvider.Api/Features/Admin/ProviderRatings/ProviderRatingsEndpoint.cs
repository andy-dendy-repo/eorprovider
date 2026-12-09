using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;

namespace EorProvider.Api.Features.Admin.ProviderRatings;

/// <summary>
/// PUT /api/admin/providers/{id}/ratings/{platform} (<c>g2</c>, <c>trustpilot</c>, <c>capterra</c>): create (201) or replace
/// (200) one rating; DELETE removes it (204). 404 for an unknown provider (or, on DELETE, no such row); 400 for an unknown
/// platform or invalid body. Needs <c>X-Import-Key</c> (<see cref="AdminApi"/>).
/// </summary>
public static class ProviderRatingsEndpoint
{
    public static IEndpointRouteBuilder MapProviderRatings(this IEndpointRouteBuilder app)
    {
        var group = app.MapAdminApi();
        group.MapPut("/providers/{id:int}/ratings/{platform}", PutAsync)
            .WithName("AdminPutProviderRating")
            .WithJsonBody<ProviderRatingRequest>();
        group.MapDelete("/providers/{id:int}/ratings/{platform}", DeleteAsync).WithName("AdminDeleteProviderRating");
        return app;
    }

    private static async Task<Results<Ok<ProviderRatingRow>, Created<ProviderRatingRow>, NotFound, ValidationProblem>> PutAsync(
        int id,
        string platform,
        HttpRequest httpRequest,
        AppDbContext db,
        [FromServices] IOutputCacheStore outputCache,
        [FromServices] TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var (body, problem) = await AdminApi.ReadJsonAsync<ProviderRatingRequest>(httpRequest, cancellationToken);
        if (problem is not null)
        {
            return problem;
        }

        var result = await ProviderRatingsHandler.UpsertAsync(db, outputCache, id, platform, body!, clock.GetUtcNow(), cancellationToken);
        return WriteResult.ToHttp(result, row => $"{AdminApi.Prefix}/providers/{id}/ratings/{row.Platform}");
    }

    private static async Task<Results<NoContent, NotFound>> DeleteAsync(
        int id,
        string platform,
        AppDbContext db,
        [FromServices] IOutputCacheStore outputCache,
        [FromServices] TimeProvider clock,
        CancellationToken cancellationToken) =>
        await ProviderRatingsHandler.DeleteAsync(db, outputCache, id, platform, clock.GetUtcNow(), cancellationToken)
            ? TypedResults.NoContent()
            : TypedResults.NotFound();
}
