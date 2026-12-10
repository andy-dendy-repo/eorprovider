using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;

namespace EorProvider.Api.Features.Admin.DeleteProvider;

/// <summary><c>DELETE /api/admin/providers/{id}</c>: deletes the provider permanently (204), with its facts and aliases.</summary>
public static class DeleteProviderEndpoint
{
    public static IEndpointRouteBuilder MapDeleteProvider(this IEndpointRouteBuilder app)
    {
        app.MapAdminProviders("Admin: providers").MapDelete("/{id:int}", async (
                int id,
                AppDbContext db,
                [FromServices] IOutputCacheStore outputCache,
                CancellationToken cancellationToken) =>
                (await DeleteProviderHandler.DeleteAsync(db, outputCache, id, cancellationToken)).ToNoContentResult())
            .WithName("AdminDeleteProvider")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound);
        return app;
    }
}
