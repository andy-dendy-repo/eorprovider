using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;

namespace EorProvider.Api.Features.Admin.ProviderAliases;

/// <summary>
/// POST /api/admin/providers/{id}/aliases adds an alias (201; 409 when any provider already has it); DELETE
/// .../aliases/{aliasId} removes one (204). 404 for an unknown provider or an alias of another provider. Needs
/// <c>X-Import-Key</c> (<see cref="AdminApi"/>).
/// </summary>
public static class ProviderAliasesEndpoint
{
    public static IEndpointRouteBuilder MapProviderAliases(this IEndpointRouteBuilder app)
    {
        var group = app.MapAdminApi();
        group.MapPost("/providers/{id:int}/aliases", AddAsync)
            .WithName("AdminAddProviderAlias")
            .WithJsonBody<ProviderAliasRequest>()
            .ProducesValidationProblem(StatusCodes.Status409Conflict);
        group.MapDelete("/providers/{id:int}/aliases/{aliasId:int}", DeleteAsync).WithName("AdminDeleteProviderAlias");
        return app;
    }

    private static async Task<Results<Created<ProviderAliasRow>, NotFound, ValidationProblem, Conflict<HttpValidationProblemDetails>>> AddAsync(
        int id,
        HttpRequest httpRequest,
        AppDbContext db,
        [FromServices] IOutputCacheStore outputCache,
        [FromServices] TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var (body, problem) = await AdminApi.ReadJsonAsync<ProviderAliasRequest>(httpRequest, cancellationToken);
        if (problem is not null)
        {
            return problem;
        }

        var result = await ProviderAliasesHandler.AddAsync(db, outputCache, id, body!, clock.GetUtcNow(), cancellationToken);
        return result.Status switch
        {
            WriteStatus.Created or WriteStatus.Saved => TypedResults.Created($"{AdminApi.Prefix}/providers/{id}/aliases/{result.Value!.Id}", result.Value),
            WriteStatus.NotFound => TypedResults.NotFound(),
            WriteStatus.Conflict => TypedResults.Conflict(new HttpValidationProblemDetails(result.Errors.ToDictionary())
            {
                Status = StatusCodes.Status409Conflict,
                Title = "The alias is taken.",
            }),
            _ => TypedResults.ValidationProblem(result.Errors.ToDictionary()),
        };
    }

    private static async Task<Results<NoContent, NotFound>> DeleteAsync(
        int id,
        int aliasId,
        AppDbContext db,
        [FromServices] IOutputCacheStore outputCache,
        [FromServices] TimeProvider clock,
        CancellationToken cancellationToken) =>
        await ProviderAliasesHandler.DeleteAsync(db, outputCache, id, aliasId, clock.GetUtcNow(), cancellationToken)
            ? TypedResults.NoContent()
            : TypedResults.NotFound();
}
