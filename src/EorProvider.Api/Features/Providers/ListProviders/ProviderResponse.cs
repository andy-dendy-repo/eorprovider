namespace EorProvider.Api.Features.Providers.ListProviders;

/// <summary>One EOR provider row in the comparison table.</summary>
public sealed record ProviderResponse(
    long Id,
    string Name,
    string Website,
    long BasePriceUsd,
    long CountriesCovered);
