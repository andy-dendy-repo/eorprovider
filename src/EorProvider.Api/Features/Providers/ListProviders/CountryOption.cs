namespace EorProvider.Api.Features.Providers.ListProviders;

/// <summary>One entry of the listing's country filter.</summary>
/// <param name="Code">ISO 3166-1 alpha-2, the filter value.</param>
/// <param name="Name">English name, the label.</param>
public sealed record CountryOption(string Code, string Name);
