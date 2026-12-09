namespace EorProvider.Api.Domain;

/// <summary>A service a provider can offer (EOR, global payroll, PEO, ...). Seeded by migration; providers link to it through <see cref="ProviderService"/>.</summary>
public sealed class Service
{
    public int Id { get; set; }
    /// <summary>URL-safe unique key, e.g. "global-payroll"; the value of the listing's <c>service</c> filter.</summary>
    public required string Slug { get; set; }
    /// <summary>English label, e.g. "Global payroll".</summary>
    public required string Name { get; set; }
    /// <summary>Display order (ascending).</summary>
    public int SortOrder { get; set; }
}
