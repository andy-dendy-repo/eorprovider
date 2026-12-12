using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace EorProvider.Api.Features.Admin.EditProvider;

/// <summary>
/// Core fields of a provider: the JSON body of <c>POST /api/admin/providers</c> and <c>PUT /api/admin/providers/{id}</c>, and the
/// admin form (<c>Input.*</c>). Facts, services and visibility have their own endpoints. <see cref="EditProviderHandler"/>
/// normalizes and validates every field; <c>[Display]</c> only names the form labels. PUT is a full replace: a field left out
/// becomes null, so GET the provider first and send the whole record back.
/// </summary>
[Description("Core fields of a provider. PUT replaces every field: a field left out becomes null, so GET first and send the whole record.")]
public sealed record ProviderInput
{
    public const int MaxPriceUsd = 100_000;
    public const int MaxCountries = 300;
    public const int MaxSortOrder = 10_000;

    [Description("Display name; unique (case-insensitive).")]
    public string? Name { get; set; }

    [Description("URL key of the public page /providers/{slug}: lowercase letters and digits separated by single hyphens; unique.")]
    public string? Slug { get; set; }

    [Description("Absolute http(s) URL.")]
    public string? Website { get; set; }

    [Description("Plain-text description shown under the name on the provider page: 2 to 4 short, neutral paragraphs separated by a "
        + "blank line, no HTML or Markdown, at most 2000 characters. Empty = the page shows its template sentence.")]
    public string? Description { get; set; }

    [Display(Name = "EOR from (USD per employee per month)")]
    [Description("\"EOR from\" price, whole USD per employee per month, 0 to 100000. Not recomputed from the price rows by admin edits.")]
    public int? BasePriceUsd { get; set; }

    [Display(Name = "Countries covered")]
    [Description("The provider's claim of countries covered, 0 to 300.")]
    public int? CountriesCovered { get; set; }

    [Display(Name = "Founded year")]
    [Description("1800 to next year.")]
    public int? FoundedYear { get; set; }

    [Display(Name = "Headquarters country")]
    [Description("ISO 3166-1 alpha-2 code from the Countries table (case-insensitive); empty for unknown.")]
    public string? HeadquartersCountry { get; set; }

    [Display(Name = "Entity model")]
    [Description("Unknown, OwnedEntities, Partner, Hybrid or Aggregator (case-insensitive); empty = Unknown.")]
    public string? EntityModel { get; set; }

    [Display(Name = "Owned entities")]
    [Description("Number of own legal entities, 0 to 300.")]
    public int? OwnedEntities { get; set; }

    [Display(Name = "Sort order")]
    [Description("Position in public provider lists (listing, API, MCP search, service pages), 0 to 10000: lower first; null = "
        + "after every numbered provider; ties by name. Admin-only, never shown publicly; imports leave it alone.")]
    public int? SortOrder { get; set; }
}

/// <summary>A provider's core fields as stored: the admin API response and the source of the edit form.</summary>
/// <param name="Description">Plain text, paragraphs separated by a blank line (<c>\n\n</c>); null = template lead.</param>
/// <param name="EntityModel">Enum name, e.g. <c>OwnedEntities</c>.</param>
/// <param name="IsVisible">False: hidden from the public site (see the visibility endpoint).</param>
/// <param name="SortOrder">Editor-set position in public lists (lower first, null last); admin-only.</param>
public sealed record ProviderCore(
    int Id,
    string Name,
    string? Slug,
    string? Website,
    string? Description,
    int? BasePriceUsd,
    int? CountriesCovered,
    int? FoundedYear,
    string? HeadquartersCountry,
    string EntityModel,
    int? OwnedEntities,
    int? SortOrder,
    bool IsVisible,
    DateTimeOffset UpdatedAt);

/// <summary>One option of the headquarters country select.</summary>
public sealed record CountryChoice(string Code, string Name);
