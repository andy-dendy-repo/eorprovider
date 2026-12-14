using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.Api.Features.Site.Dataset;

/// <summary>GET /dataset/eor-providers.csv and /dataset/eor-providers.json: the open dataset as downloadable files (CC BY 4.0).</summary>
public static class DatasetDownloadEndpoint
{
    public static IEndpointRouteBuilder MapDatasetDownloads(this IEndpointRouteBuilder app)
    {
        app.MapGet(DatasetFiles.CsvPath, async (AppDbContext db, SiteSettings site, CancellationToken cancellationToken) =>
                TypedResults.File(DatasetFiles.Csv((await DatasetQuery.LoadAsync(db, site, cancellationToken)).Rows), "text/csv; charset=utf-8", "eor-providers.csv"))
            .CacheOutput(SiteCache.PagesPolicy)
            .ExcludeFromDescription();
        app.MapGet(DatasetFiles.JsonPath, async (AppDbContext db, SiteSettings site, CancellationToken cancellationToken) =>
                TypedResults.File(DatasetFiles.Json(await DatasetQuery.LoadAsync(db, site, cancellationToken), site), "application/json; charset=utf-8", "eor-providers.json"))
            .CacheOutput(SiteCache.PagesPolicy)
            .ExcludeFromDescription();
        return app;
    }
}
