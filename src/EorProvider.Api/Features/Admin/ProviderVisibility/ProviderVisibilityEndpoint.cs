using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;

namespace EorProvider.Api.Features.Admin.ProviderVisibility;

/// <summary><c>PATCH /api/admin/providers/{id}/visibility</c> with <c>{"isVisible": false}</c> hides a provider; <c>true</c> shows it.</summary>
public static class ProviderVisibilityEndpoint
{
    public static IEndpointRouteBuilder MapProviderVisibility(this IEndpointRouteBuilder app)
    {
        app.MapAdminProviders("Admin: visibility").MapPatch("/{id:int}/visibility", async (
                int id,
                [FromBody] VisibilityInput? input,
                AppDbContext db,
                [FromServices] IOutputCacheStore outputCache,
                TimeProvider clock,
                CancellationToken cancellationToken) =>
                (await ProviderVisibilityHandler.SetAsync(db, outputCache, clock, id, input, cancellationToken)).ToOkResult())
            .WithName("AdminSetProviderVisibility")
            .Produces<ProviderVisibilityResult>()
            .Produces<HttpValidationProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound);
        return app;
    }
}
