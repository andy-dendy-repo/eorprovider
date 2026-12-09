namespace EorProvider.Api.Domain;

/// <summary>A country the provider covers. One row per provider and country.</summary>
public sealed class ProviderCountry : IProviderFact
{
    public int Id { get; set; }
    public int ProviderId { get; set; }
    public string? SourceUrl { get; set; }
    public DateOnly? VerifiedOn { get; set; }
    public int? SourceItemId { get; set; }
    public SourceItem? SourceItem { get; set; }

    /// <summary>ISO 3166-1 alpha-2; references <see cref="Domain.Country.Code"/>.</summary>
    public required string CountryCode { get; set; }
    public Country? Country { get; set; }
    public CountryCoverage Coverage { get; set; }
    public string? LegalEntityName { get; set; }
}

public enum CountryCoverage { Unknown, OwnedEntity, Partner }
