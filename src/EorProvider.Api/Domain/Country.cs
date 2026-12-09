namespace EorProvider.Api.Domain;

/// <summary>An ISO 3166-1 country (plus Kosovo, XK). Seeded by migration; facts reference it by <see cref="Code"/>.</summary>
public sealed class Country
{
    /// <summary>ISO 3166-1 alpha-2, upper-case. Primary key.</summary>
    public required string Code { get; set; }
    /// <summary>ISO 3166-1 alpha-3, upper-case.</summary>
    public required string Alpha3 { get; set; }
    /// <summary>Common English name, e.g. "United States".</summary>
    public required string Name { get; set; }
    /// <summary>URL-safe unique key, e.g. "united-states".</summary>
    public required string Slug { get; set; }
    /// <summary>UN M49 continent, e.g. "Europe".</summary>
    public required string Region { get; set; }
}
