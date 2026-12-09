using System.ComponentModel.DataAnnotations;
using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;

namespace EorProvider.Api.Features.Admin.EditProvider;

/// <summary>
/// The provider form (create and edit), bound from the POST. Attributes cover required fields, lengths and number ranges;
/// <see cref="EditProviderPageModel"/> normalizes and checks the rest (slug format, URL, year, country, uniqueness).
/// </summary>
public sealed class ProviderForm
{
    public const int MaxPriceUsd = 100_000;
    public const int MaxCountries = 300;

    [Required(ErrorMessage = "Enter the provider name.")]
    [StringLength(FieldLengths.Name)]
    public string? Name { get; set; }

    [Required(ErrorMessage = "Enter a slug.")]
    [StringLength(FieldLengths.Slug)]
    public string? Slug { get; set; }

    [StringLength(FieldLengths.Website)]
    public string? Website { get; set; }

    [Display(Name = "EOR from (USD per employee per month)")]
    [Range(0, MaxPriceUsd)]
    public int? BasePriceUsd { get; set; }

    [Display(Name = "Countries covered")]
    [Range(0, MaxCountries)]
    public int? CountriesCovered { get; set; }

    [Display(Name = "Founded year")]
    public int? FoundedYear { get; set; }

    /// <summary>ISO 3166-1 alpha-2 code from the Countries table; empty for unknown.</summary>
    [Display(Name = "Headquarters country")]
    public string? HeadquartersCountry { get; set; }

    [Display(Name = "Entity model")]
    public EntityModel EntityModel { get; set; }

    /// <summary>Checked services (one value per checkbox); combined into <see cref="ProviderServices"/> flags.</summary>
    public List<ProviderServices> Services { get; set; } = [];

    [Display(Name = "Owned entities")]
    [Range(0, MaxCountries)]
    public int? OwnedEntities { get; set; }
}
