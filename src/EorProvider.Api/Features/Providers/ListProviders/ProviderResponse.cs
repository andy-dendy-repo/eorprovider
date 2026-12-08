namespace EorProvider.Api.Features.Providers.ListProviders;

/// <summary>One EOR provider row in the comparison table. Imported providers may lack website, price or coverage.</summary>
public sealed record ProviderResponse(
    int Id,
    string Name,
    string? Website,
    int? BasePriceUsd,
    int? CountriesCovered);
