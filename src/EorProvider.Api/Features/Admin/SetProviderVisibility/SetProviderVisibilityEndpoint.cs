using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;

namespace EorProvider.Api.Features.Admin.SetProviderVisibility;

/// <summary>
/// PATCH /api/admin/providers/{id}/visibility with <c>{"isVisible": false}</c>: hides (or shows) a provider; 204, or 404 for an
/// unknown id. Needs <c>X-Import-Key</c> (<see cref="AdminApi"/>).
/// </summary>
public static class SetProviderVisibilityEndpoint
{
    public static IEndpointRouteBuilder MapSetProviderVisibility(this IEndpointRouteBuilder app)
    {
        app.MapAdminApi()
            .MapPatch("/providers/{id:int}/visibility", HandleAsync)
            .WithName("AdminSetProviderVisibility")
            .WithJsonBody<SetProviderVisibilityRequest>();
        return app;
    }

    private static async Task<Results<NoContent, NotFound, ValidationProblem>> HandleAsync(
        int id,
        HttpRequest httpRequest,
        AppDbContext db,
        [FromServices] IOutputCacheStore outputCache,
        [FromServices] TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var (body, problem) = await AdminApi.ReadJsonAsync<SetProviderVisibilityRequest>(httpRequest, cancellationToken);
        if (problem is not null)
        {
            return problem;
        }

        if (body!.IsVisible is not { } isVisible)
        {
            return AdminApi.Invalid("isVisible", "Required: true or false.");
        }

        return await SetProviderVisibilityHandler.HandleAsync(db, outputCache, id, isVisible, clock.GetUtcNow(), cancellationToken)
            ? TypedResults.NoContent()
            : TypedResults.NotFound();
    }
}
