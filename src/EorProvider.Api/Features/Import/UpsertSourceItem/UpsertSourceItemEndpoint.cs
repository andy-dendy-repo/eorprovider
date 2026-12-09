using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.Api.Features.Import.UpsertSourceItem;

/// <summary>
/// PUT /api/import/items: upsert one imported source item and its provider payload.
/// Needs header <c>X-Import-Key</c> equal to config <c>Import:ApiKey</c>; without a configured key the endpoint is 404
/// (<see cref="AdminApi.RequireAccessKey{TBuilder}"/>).
/// </summary>
public static class UpsertSourceItemEndpoint
{
    public static IEndpointRouteBuilder MapUpsertSourceItem(this IEndpointRouteBuilder app)
    {
        app.MapPut("/api/import/items", HandleAsync)
            .RequireAccessKey() // X-Import-Key; described in the admin OpenAPI document, not the public one
            .WithName("UpsertSourceItem")
            .WithJsonBody<UpsertSourceItemRequest>();
        return app;
    }

    // The body is read here, not bound by the framework, so the key filter runs before any parsing.
    private static async Task<Results<Ok<UpsertSourceItemResponse>, ValidationProblem>> HandleAsync(
        HttpRequest httpRequest,
        AppDbContext db,
        [FromServices] IOutputCacheStore outputCache,
        CancellationToken cancellationToken)
    {
        var (body, problem) = await AdminApi.ReadJsonAsync<UpsertSourceItemRequest>(httpRequest, cancellationToken);
        if (problem is not null)
        {
            return problem;
        }

        var countryRows = await db.Countries.AsNoTracking()
            .Select(c => new { c.Code, c.Alpha3, c.Name })
            .ToListAsync(cancellationToken);
        var countries = new CountryResolver(countryRows.Select(c => (c.Code, c.Alpha3, c.Name)));

        var (request, errors) = UpsertSourceItemValidator.Validate(body, countries);
        if (request is null)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var response = await UpsertSourceItemHandler.HandleAsync(db, request, DateTimeOffset.UtcNow, cancellationToken);
        if (response.Status != UpsertStatus.Unchanged)
        {
            await outputCache.EvictByTagAsync(SiteCache.ProvidersTag, cancellationToken); // pages and SEO files show the new data
        }

        return TypedResults.Ok(response);
    }
}
