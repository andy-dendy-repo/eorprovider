namespace EorProvider.Api.Features.Providers.ListProviders;

/// <summary>One page of providers. <paramref name="Total"/> counts every provider matching the filters.</summary>
public sealed record ProviderListResponse(IReadOnlyList<ProviderSummary> Items, int Page, int PageSize, int Total);
