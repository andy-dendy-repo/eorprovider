using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;

namespace EorProvider.Api.Features.Admin.EditProvider;

/// <summary>
/// Admin API for a provider's core fields: <c>GET /api/admin/providers/{id}</c>, <c>POST /api/admin/providers</c> (201) and
/// <c>PUT /api/admin/providers/{id}</c> (core fields only; facts, services and visibility have their own endpoints).
/// </summary>
public static class EditProviderEndpoint
{
    public static IEndpointRouteBuilder MapEditProvider(this IEndpointRouteBuilder app)
    {
        var group = app.MapAdminProviders("Admin: providers");

        group.MapGet("/{id:int}", async (int id, AppDbContext db, CancellationToken cancellationToken) =>
                (await EditProviderHandler.GetAsync(db, id, cancellationToken)).ToOkResult())
            .WithName("AdminGetProvider")
            .Produces<ProviderCore>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapPost("/", async (
                [FromBody] ProviderInput? input,
                AppDbContext db,
                [FromServices] IOutputCacheStore outputCache,
                TimeProvider clock,
                CancellationToken cancellationToken) =>
                (await EditProviderHandler.CreateAsync(db, outputCache, clock, input, cancellationToken))
                    .ToCreatedResult(p => AdminApi.ProviderUrl(p.Id)))
            .WithName("AdminCreateProvider")
            .Produces<ProviderCore>(StatusCodes.Status201Created)
            .Produces<HttpValidationProblemDetails>(StatusCodes.Status400BadRequest);

        group.MapPut("/{id:int}", async (
                int id,
                [FromBody] ProviderInput? input,
                AppDbContext db,
                [FromServices] IOutputCacheStore outputCache,
                TimeProvider clock,
                CancellationToken cancellationToken) =>
                (await EditProviderHandler.UpdateAsync(db, outputCache, clock, id, input, cancellationToken)).ToOkResult())
            .WithName("AdminUpdateProvider")
            .Produces<ProviderCore>()
            .Produces<HttpValidationProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound);

        return app;
    }
}
