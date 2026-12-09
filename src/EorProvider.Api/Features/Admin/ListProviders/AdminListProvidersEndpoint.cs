using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;

namespace EorProvider.Api.Features.Admin.ListProviders;

/// <summary>
/// GET /api/admin/providers?q=&amp;page=: the admin provider list (hidden providers included, with <c>isVisible</c>), 50 per
/// page. Same query as the admin home page. Needs <c>X-Import-Key</c> (<see cref="AdminApi"/>).
/// </summary>
public static class AdminListProvidersEndpoint
{
    public static IEndpointRouteBuilder MapAdminListProviders(this IEndpointRouteBuilder app)
    {
        app.MapAdminApi().MapGet("/providers", HandleAsync).WithName("AdminListProviders");
        return app;
    }

    private static async Task<AdminProviderListResponse> HandleAsync(
        AppDbContext db,
        [FromQuery(Name = "q")] string? search,
        CancellationToken cancellationToken,
        [FromQuery(Name = "page")] int page = 1) =>
        await AdminProviderListQuery.HandleAsync(db, search, page, cancellationToken);
}
