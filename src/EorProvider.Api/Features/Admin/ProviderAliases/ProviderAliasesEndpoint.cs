using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;

namespace EorProvider.Api.Features.Admin.ProviderAliases;

/// <summary>
/// A provider's aliases: <c>GET /api/admin/providers/{id}/aliases</c>, <c>POST .../aliases</c> (201) and
/// <c>DELETE .../aliases/{aliasId}</c> (204).
/// </summary>
public static class ProviderAliasesEndpoint
{
    public static IEndpointRouteBuilder MapProviderAliases(this IEndpointRouteBuilder app)
    {
        var group = app.MapAdminProviders("Admin: aliases");

        group.MapGet("/{id:int}/aliases", async (int id, AppDbContext db, CancellationToken cancellationToken) =>
                (await ProviderAliasesHandler.ListAsync(db, id, cancellationToken)).ToOkResult())
            .WithName("AdminListProviderAliases")
            .Produces<IReadOnlyList<AliasRow>>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapPost("/{id:int}/aliases", async (
                int id,
                [FromBody] AliasInput? input,
                AppDbContext db,
                [FromServices] IOutputCacheStore outputCache,
                TimeProvider clock,
                CancellationToken cancellationToken) =>
                (await ProviderAliasesHandler.AddAsync(db, outputCache, clock, id, input, cancellationToken))
                    .ToCreatedResult(alias => AdminApi.ProviderUrl(id, $"aliases/{alias.Id}")))
            .WithName("AdminAddProviderAlias")
            .Produces<AliasRow>(StatusCodes.Status201Created)
            .Produces<HttpValidationProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound);

        group.MapDelete("/{id:int}/aliases/{aliasId:int}", async (
                int id,
                int aliasId,
                AppDbContext db,
                [FromServices] IOutputCacheStore outputCache,
                TimeProvider clock,
                CancellationToken cancellationToken) =>
                (await ProviderAliasesHandler.DeleteAsync(db, outputCache, clock, id, aliasId, cancellationToken)).ToNoContentResult())
            .WithName("AdminDeleteProviderAlias")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound);

        return app;
    }
}
