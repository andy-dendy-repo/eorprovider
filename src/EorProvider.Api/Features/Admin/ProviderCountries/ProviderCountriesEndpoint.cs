using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;

namespace EorProvider.Api.Features.Admin.ProviderCountries;

/// <summary>
/// A provider's countries: <c>GET /api/admin/providers/{id}/countries</c>, <c>PUT .../countries/{code}</c> (upsert, ISO alpha-2)
/// and <c>DELETE .../countries/{code}</c> (204).
/// </summary>
public static class ProviderCountriesEndpoint
{
    public static IEndpointRouteBuilder MapProviderCountries(this IEndpointRouteBuilder app)
    {
        var group = app.MapAdminProviders("Admin: countries");

        group.MapGet("/{id:int}/countries", async (int id, AppDbContext db, CancellationToken cancellationToken) =>
                (await ProviderCountriesHandler.ListAsync(db, id, cancellationToken)).ToOkResult())
            .WithName("AdminListProviderCountries")
            .Produces<IReadOnlyList<CountryRow>>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapPut("/{id:int}/countries/{code}", async (
                int id,
                string code,
                [FromBody] CountryInput? input,
                AppDbContext db,
                [FromServices] IOutputCacheStore outputCache,
                TimeProvider clock,
                CancellationToken cancellationToken) =>
                (await ProviderCountriesHandler.UpsertAsync(db, outputCache, clock, id, code, input, cancellationToken)).ToOkResult())
            .WithName("AdminUpsertProviderCountry")
            .Produces<CountryRow>()
            .Produces<HttpValidationProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound);

        group.MapDelete("/{id:int}/countries/{code}", async (
                int id,
                string code,
                AppDbContext db,
                [FromServices] IOutputCacheStore outputCache,
                TimeProvider clock,
                CancellationToken cancellationToken) =>
                (await ProviderCountriesHandler.DeleteAsync(db, outputCache, clock, id, code, cancellationToken)).ToNoContentResult())
            .WithName("AdminDeleteProviderCountry")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound);

        return app;
    }
}
