using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;

namespace EorProvider.Api.Features.Admin.ProviderTerms;

/// <summary>
/// PUT /api/admin/providers/{id}/terms/{kind} (kind kebab-case, e.g. <c>fx-markup</c>): create (201) or replace (200) one term;
/// DELETE removes it (204). 404 for an unknown provider (or, on DELETE, no such row); 400 for an unknown kind or invalid body.
/// Needs <c>X-Import-Key</c> (<see cref="AdminApi"/>).
/// </summary>
public static class ProviderTermsEndpoint
{
    public static IEndpointRouteBuilder MapProviderTerms(this IEndpointRouteBuilder app)
    {
        var group = app.MapAdminApi();
        group.MapPut("/providers/{id:int}/terms/{kind}", PutAsync)
            .WithName("AdminPutProviderTerm")
            .WithJsonBody<ProviderTermRequest>();
        group.MapDelete("/providers/{id:int}/terms/{kind}", DeleteAsync).WithName("AdminDeleteProviderTerm");
        return app;
    }

    private static async Task<Results<Ok<ProviderTermRow>, Created<ProviderTermRow>, NotFound, ValidationProblem>> PutAsync(
        int id,
        string kind,
        HttpRequest httpRequest,
        AppDbContext db,
        [FromServices] IOutputCacheStore outputCache,
        [FromServices] TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var (body, problem) = await AdminApi.ReadJsonAsync<ProviderTermRequest>(httpRequest, cancellationToken);
        if (problem is not null)
        {
            return problem;
        }

        var result = await ProviderTermsHandler.UpsertAsync(db, outputCache, id, kind, body!, clock.GetUtcNow(), cancellationToken);
        return WriteResult.ToHttp(result, row => $"{AdminApi.Prefix}/providers/{id}/terms/{row.Kind}");
    }

    private static async Task<Results<NoContent, NotFound>> DeleteAsync(
        int id,
        string kind,
        AppDbContext db,
        [FromServices] IOutputCacheStore outputCache,
        [FromServices] TimeProvider clock,
        CancellationToken cancellationToken) =>
        await ProviderTermsHandler.DeleteAsync(db, outputCache, id, kind, clock.GetUtcNow(), cancellationToken)
            ? TypedResults.NoContent()
            : TypedResults.NotFound();
}
