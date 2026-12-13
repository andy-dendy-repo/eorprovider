using System.Linq.Expressions;

namespace EorProvider.Api.Domain;

/// <summary>An EOR provider listed in the comparison.</summary>
public sealed class Provider
{
    public int Id { get; set; }
    /// <summary>URL-safe unique key. Set for every imported provider; null only for rows entered before imports existed.</summary>
    public string? Slug { get; set; }
    public required string Name { get; set; }
    public string? Website { get; set; }
    /// <summary>
    /// Editor-written plain-text description (no HTML or Markdown): short paragraphs separated by a blank line, at most 2,000
    /// characters. Shown under the name on the provider page; null falls back to the template lead. Admin-only input; the
    /// import leaves it alone.
    /// </summary>
    public string? Description { get; set; }
    /// <summary>"EOR from" price: monthly per employee, whole USD. Recomputed from <see cref="Prices"/> after each import.</summary>
    public int? BasePriceUsd { get; set; }
    /// <summary>The provider's own claim of countries covered.</summary>
    public int? CountriesCovered { get; set; }
    public int? FoundedYear { get; set; }
    /// <summary>ISO 3166-1 alpha-2; references <see cref="Country.Code"/>.</summary>
    public string? HeadquartersCountry { get; set; }
    public Country? Headquarters { get; set; }
    public EntityModel EntityModel { get; set; }
    public int? OwnedEntities { get; set; }
    /// <summary>
    /// False hides the provider and all its facts from the public site, API, MCP tools and SEO files (EF global query filters);
    /// admin and import queries ignore the filters. New providers start visible.
    /// </summary>
    public bool IsVisible { get; set; } = true;
    /// <summary>
    /// Editor-set position in public provider lists (listing, API, MCP search, service pages): lower first, null last, then
    /// name. Admin-only: never returned publicly; the import leaves it alone.
    /// </summary>
    public int? SortOrder { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public List<ProviderAlias> Aliases { get; set; } = [];
    public List<ProviderPrice> Prices { get; set; } = [];
    public List<ProviderTerm> Terms { get; set; } = [];
    public List<ProviderCountry> Countries { get; set; } = [];
    public List<ProviderRating> Ratings { get; set; } = [];
    public List<ProviderService> Services { get; set; } = [];

    /// <summary>A provider page with a slug and at least a price or a country count (otherwise it is thin and <c>noindex</c>).</summary>
    public static Expression<Func<Provider, bool>> Indexable { get; } =
        p => p.Slug != null && (p.BasePriceUsd != null || p.CountriesCovered != null);

    /// <summary>Same rule as <see cref="Indexable"/> for a loaded provider.</summary>
    public static bool IsIndexable(int? basePriceUsd, int? countriesCovered) =>
        basePriceUsd is not null || countriesCovered is not null;
}

public enum EntityModel { Unknown, OwnedEntities, Partner, Hybrid, Aggregator }
