using EorProvider.Api.Domain;
using Microsoft.AspNetCore.Mvc;

namespace EorProvider.Api.Features.Providers.ListProviders;

/// <summary>
/// Raw query values for GET /api/providers. Everything is a string so that bad input becomes a 400 ValidationProblem
/// from <see cref="ListProvidersQuery.Parse"/> instead of a binding failure. There is no sort parameter: the order is fixed
/// (<see cref="ProviderOrder.InEditorsOrder"/>), and a <c>sort</c> value from old links is not bound, so it is ignored.
/// </summary>
public sealed record ListProvidersRequest(
    [FromQuery(Name = "q")] string? Q,
    [FromQuery(Name = "country")] string? Country,
    [FromQuery(Name = "ownedEntity")] string? OwnedEntity,
    [FromQuery(Name = "service")] string? Service,
    [FromQuery(Name = "entityModel")] string? EntityModel,
    [FromQuery(Name = "minPrice")] string? MinPrice,
    [FromQuery(Name = "maxPrice")] string? MaxPrice,
    [FromQuery(Name = "hasPrice")] string? HasPrice,
    [FromQuery(Name = "minCountries")] string? MinCountries,
    [FromQuery(Name = "page")] string? Page,
    [FromQuery(Name = "pageSize")] string? PageSize);
