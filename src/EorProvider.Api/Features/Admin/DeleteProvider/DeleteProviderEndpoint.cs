using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;

namespace EorProvider.Api.Features.Admin.DeleteProvider;

/// <summary>
/// DELETE /api/admin/providers/{id}: deletes the provider like the admin delete page; 204, or 404 for an unknown id. When
/// unsure, hide it instead (<c>PATCH .../visibility</c>). Needs <c>X-Import-Key</c> (<see cref="AdminApi"/>).
/// </summary>
public static class DeleteProviderEndpoint
{
    public static IEndpointRouteBuilder MapDeleteProvider(this IEndpointRouteBuilder app)
    {
        app.MapAdminApi().MapDelete("/providers/{id:int}", HandleAsync).WithName("AdminDeleteProvider");
        return app;
    }

    private static async Task<Results<NoContent, NotFound>> HandleAsync(
        int id, AppDbContext db, [FromServices] IOutputCacheStore outputCache, CancellationToken cancellationToken) =>
        await DeleteProviderHandler.HandleAsync(db, outputCache, id, cancellationToken) is null
            ? TypedResults.NotFound()
            : TypedResults.NoContent();
}
