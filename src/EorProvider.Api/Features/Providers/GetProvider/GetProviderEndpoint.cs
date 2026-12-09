using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Http.HttpResults;

namespace EorProvider.Api.Features.Providers.GetProvider;

/// <summary>GET /api/providers/{slug}: one provider's data sheet (facts with sources and check dates), or 404.</summary>
public static class GetProviderEndpoint
{
    public static IEndpointRouteBuilder MapGetProvider(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/providers/{slug}", HandleAsync)
            .WithName("GetProvider")
            .RequireRateLimiting(SiteRateLimits.PublicApiPolicy);
        return app;
    }

    private static async Task<Results<Ok<ProviderDetails>, NotFound>> HandleAsync(
        string slug,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var details = await GetProviderQuery.HandleAsync(db, slug, cancellationToken);
        return details is null ? TypedResults.NotFound() : TypedResults.Ok(details);
    }
}
