using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;

namespace EorProvider.Api.Features.Admin.ProviderTerms;

/// <summary>
/// A provider's fees and terms: <c>GET /api/admin/providers/{id}/terms</c>, <c>PUT .../terms/{kind}</c> (upsert; kind is a
/// TermKind name, case-insensitive) and <c>DELETE .../terms/{kind}</c> (204).
/// </summary>
public static class ProviderTermsEndpoint
{
    public static IEndpointRouteBuilder MapProviderTerms(this IEndpointRouteBuilder app)
    {
        var group = app.MapAdminProviders("Admin: terms");

        group.MapGet("/{id:int}/terms", async (int id, AppDbContext db, CancellationToken cancellationToken) =>
                (await ProviderTermsHandler.ListAsync(db, id, cancellationToken)).ToOkResult())
            .WithName("AdminListProviderTerms")
            .Produces<IReadOnlyList<TermRow>>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapPut("/{id:int}/terms/{kind}", async (
                int id,
                string kind,
                [FromBody] TermInput? input,
                AppDbContext db,
                [FromServices] IOutputCacheStore outputCache,
                TimeProvider clock,
                CancellationToken cancellationToken) =>
                (await ProviderTermsHandler.UpsertAsync(db, outputCache, clock, id, kind, input, cancellationToken)).ToOkResult())
            .WithName("AdminUpsertProviderTerm")
            .Produces<TermRow>()
            .Produces<HttpValidationProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound);

        group.MapDelete("/{id:int}/terms/{kind}", async (
                int id,
                string kind,
                AppDbContext db,
                [FromServices] IOutputCacheStore outputCache,
                TimeProvider clock,
                CancellationToken cancellationToken) =>
                (await ProviderTermsHandler.DeleteAsync(db, outputCache, clock, id, kind, cancellationToken)).ToNoContentResult())
            .WithName("AdminDeleteProviderTerm")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound);

        return app;
    }
}
