using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.Api.Features.Admin.ListProviders;

/// <summary><c>GET /api/admin/providers?q=&amp;page=</c>: every provider, hidden ones included, 50 per page, searchable by name or slug.</summary>
public static class AdminListProvidersEndpoint
{
    public static IEndpointRouteBuilder MapAdminListProviders(this IEndpointRouteBuilder app)
    {
        app.MapAdminProviders("Admin: providers").MapGet("/", async (string? q, int? page, AppDbContext db, CancellationToken cancellationToken) =>
                TypedResults.Ok(await AdminListProvidersHandler.ListAsync(db, q, page ?? 1, cancellationToken)))
            .WithName("AdminListProviders");
        return app;
    }
}
