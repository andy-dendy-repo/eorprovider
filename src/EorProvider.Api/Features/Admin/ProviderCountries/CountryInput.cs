using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace EorProvider.Api.Features.Admin.ProviderCountries;

/// <summary>
/// A country the provider covers: the JSON body of <c>PUT /api/admin/providers/{id}/countries/{code}</c> (the code is in the
/// URL) and the Countries tab form (<c>Input.*</c>; the code is the posted <c>code</c> field).
/// </summary>
public sealed record CountryInput
{
    [Description("Unknown (default), OwnedEntity or Partner.")]
    public string? Coverage { get; set; }

    [Display(Name = "Legal entity name")]
    [Description("Name of the provider's legal entity in the country.")]
    public string? LegalEntityName { get; set; }

    [Display(Name = "Source URL")]
    [Description("Vendor page that states the coverage (absolute http(s) URL).")]
    public string? SourceUrl { get; set; }

    [Display(Name = "Verified on")]
    [Description("Date the fact was checked (yyyy-MM-dd).")]
    public DateOnly? VerifiedOn { get; set; }
}

/// <summary>A stored country fact.</summary>
/// <param name="CountryCode">ISO 3166-1 alpha-2.</param>
/// <param name="SourceItemId">The import that wrote it; null = entered by hand (imports never overwrite it).</param>
public sealed record CountryRow(
    string CountryCode,
    string CountryName,
    string Coverage,
    string? LegalEntityName,
    string? SourceUrl,
    DateOnly? VerifiedOn,
    int? SourceItemId);

/// <summary>One option of the country select.</summary>
public sealed record CountryChoice(string Code, string Name);
