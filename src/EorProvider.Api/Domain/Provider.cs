namespace EorProvider.Api.Domain;

/// <summary>An EOR provider listed in the comparison.</summary>
public sealed class Provider
{
    public int Id { get; set; }
    /// <summary>URL-safe unique key. Set for every imported provider; null only for rows entered before imports existed.</summary>
    public string? Slug { get; set; }
    public required string Name { get; set; }
    public string? Website { get; set; }
    /// <summary>"EOR from" price: monthly per employee, whole USD. Recomputed from <see cref="Prices"/> after each import.</summary>
    public int? BasePriceUsd { get; set; }
    /// <summary>The provider's own claim of countries covered.</summary>
    public int? CountriesCovered { get; set; }
    public int? FoundedYear { get; set; }
    /// <summary>ISO 3166-1 alpha-2; references <see cref="Country.Code"/>.</summary>
    public string? HeadquartersCountry { get; set; }
    public Country? Headquarters { get; set; }
    public EntityModel EntityModel { get; set; }
    public ProviderServices Services { get; set; }
    public int? OwnedEntities { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public List<ProviderAlias> Aliases { get; set; } = [];
    public List<ProviderPrice> Prices { get; set; } = [];
    public List<ProviderTerm> Terms { get; set; } = [];
    public List<ProviderCountry> Countries { get; set; } = [];
    public List<ProviderRating> Ratings { get; set; } = [];
}

public enum EntityModel { Unknown, OwnedEntities, Partner, Hybrid, Aggregator }

[Flags]
public enum ProviderServices
{
    None = 0,
    Eor = 1,
    ContractorOfRecord = 2,
    ContractorManagement = 4,
    GlobalPayroll = 8,
    Peo = 16,
    VisaSponsorship = 32,
}
