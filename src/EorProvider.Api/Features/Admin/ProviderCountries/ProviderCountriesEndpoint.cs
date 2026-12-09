using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;

namespace EorProvider.Api.Features.Admin.ProviderCountries;

/// <summary>
/// PUT /api/admin/providers/{id}/countries/{code}: create (201) or replace (200) the provider's fact for one country;
/// DELETE removes it (204). 404 for an unknown provider (or, on DELETE, no such row); 400 for an unknown country code or invalid
/// body. Needs <c>X-Import-Key</c> (<see cref="AdminApi"/>).
/// </summary>
public static class ProviderCountriesEndpoint
{
    public static IEndpointRouteBuilder MapProviderCountries(this IEndpointRouteBuilder app)
    {
        var group = app.MapAdminApi();
        group.MapPut("/providers/{id:int}/countries/{code}", PutAsync)
            .WithName("AdminPutProviderCountry")
            .WithJsonBody<ProviderCountryRequest>();
        group.MapDelete("/providers/{id:int}/countries/{code}", DeleteAsync).WithName("AdminDeleteProviderCountry");
        return app;
    }

    private static async Task<Results<Ok<ProviderCountryRow>, Created<ProviderCountryRow>, NotFound, ValidationProblem>> PutAsync(
        int id,
        string code,
        HttpRequest httpRequest,
        AppDbContext db,
        [FromServices] IOutputCacheStore outputCache,
        [FromServices] TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var (body, problem) = await AdminApi.ReadJsonAsync<ProviderCountryRequest>(httpRequest, cancellationToken);
        if (problem is not null)
        {
            return problem;
        }

        var result = await ProviderCountriesHandler.UpsertAsync(db, outputCache, id, code, body!, clock.GetUtcNow(), cancellationToken);
        return WriteResult.ToHttp(result, row => $"{AdminApi.Prefix}/providers/{id}/countries/{row.CountryCode}");
    }

    private static async Task<Results<NoContent, NotFound>> DeleteAsync(
        int id,
        string code,
        AppDbContext db,
        [FromServices] IOutputCacheStore outputCache,
        [FromServices] TimeProvider clock,
        CancellationToken cancellationToken) =>
        await ProviderCountriesHandler.DeleteAsync(db, outputCache, id, code, clock.GetUtcNow(), cancellationToken)
            ? TypedResults.NoContent()
            : TypedResults.NotFound();
}
