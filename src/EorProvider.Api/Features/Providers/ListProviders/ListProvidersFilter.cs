using EorProvider.Api.Infrastructure.Database.Entities;

namespace EorProvider.Api.Features.Providers.ListProviders;

/// <summary>Validated, normalized list parameters produced by <see cref="ListProvidersQuery.Parse"/>.</summary>
/// <param name="Text">Search text: trimmed, lower-case, inner whitespace collapsed (same form as stored aliases). Null = no search.</param>
/// <param name="Countries">Distinct upper-case ISO alpha-2 codes; the provider must cover every one.</param>
/// <param name="OwnedEntity">When true, every country in <paramref name="Countries"/> must be covered by an owned entity.</param>
/// <param name="Services">Required services (all of them). <see cref="ProviderServices.None"/> = no filter.</param>
/// <param name="EntityModels">Allowed entity models (any of them). Empty = no filter.</param>
/// <param name="Sort">Normalized sort value accepted by <see cref="ListProvidersSort.Apply"/>.</param>
public sealed record ListProvidersFilter(
    string? Text,
    IReadOnlyList<string> Countries,
    bool OwnedEntity,
    ProviderServices Services,
    IReadOnlyList<EntityModel> EntityModels,
    int? MinPrice,
    int? MaxPrice,
    bool? HasPrice,
    int? MinCountries,
    string Sort,
    int Page,
    int PageSize);
