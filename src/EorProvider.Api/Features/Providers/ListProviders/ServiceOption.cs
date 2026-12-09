namespace EorProvider.Api.Features.Providers.ListProviders;

/// <summary>One entry of the listing's service filter.</summary>
/// <param name="Slug">The filter value, e.g. <c>global-payroll</c>.</param>
/// <param name="Name">English name, the label.</param>
public sealed record ServiceOption(string Slug, string Name);
