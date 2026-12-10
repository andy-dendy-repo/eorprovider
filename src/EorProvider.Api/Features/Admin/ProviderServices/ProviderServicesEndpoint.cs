using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;

namespace EorProvider.Api.Features.Admin.ProviderServices;

/// <summary><c>GET</c> and <c>PUT /api/admin/providers/{id}/services</c>: read or replace the provider's set of services.</summary>
public static class ProviderServicesEndpoint
{
    public static IEndpointRouteBuilder MapProviderServices(this IEndpointRouteBuilder app)
    {
        var group = app.MapAdminProviders("Admin: services");

        group.MapGet("/{id:int}/services", async (int id, AppDbContext db, CancellationToken cancellationToken) =>
                (await ProviderServicesHandler.GetAsync(db, id, cancellationToken)).ToOkResult())
            .WithName("AdminGetProviderServices")
            .Produces<ProviderServiceList>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapPut("/{id:int}/services", async (
                int id,
                [FromBody] ServicesInput? input,
                AppDbContext db,
                [FromServices] IOutputCacheStore outputCache,
                TimeProvider clock,
                CancellationToken cancellationToken) =>
                (await ProviderServicesHandler.SetAsync(db, outputCache, clock, id, input, cancellationToken)).ToOkResult())
            .WithName("AdminSetProviderServices")
            .Produces<ProviderServiceList>()
            .Produces<HttpValidationProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound);

        return app;
    }
}
