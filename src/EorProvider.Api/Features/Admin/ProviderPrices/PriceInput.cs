using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace EorProvider.Api.Features.Admin.ProviderPrices;

/// <summary>
/// One price: the JSON body of <c>POST /api/admin/providers/{id}/prices</c> and <c>PUT .../prices/{priceId}</c>, and the Prices tab
/// form (<c>Input.*</c>). Enum fields take names, case-insensitive. Natural key: service + country + plan (unique per provider).
/// </summary>
public sealed record PriceInput
{
    [Description("Eor, ContractorOfRecord, ContractorManagement, GlobalPayroll or Peo. Required.")]
    public string? Service { get; set; }

    [Description("Plan name, e.g. \"Core\"; empty for the only plan.")]
    public string? Plan { get; set; }

    [Display(Name = "Country")]
    [Description("ISO 3166-1 alpha-2 code from the Countries table (case-insensitive); empty for the global \"from\" price.")]
    public string? CountryCode { get; set; }

    [Description("Published, QuoteOnly or NotDisclosed. Required.")]
    public string? Status { get; set; }

    [Display(Name = "Amount (minor units)")]
    [Description("Amount in minor units of currency (59900 = 599.00), >= 0.")]
    public long? AmountMinor { get; set; }

    [Description("ISO 4217 code, e.g. USD.")]
    public string? Currency { get; set; }

    [Display(Name = "Amount in US cents")]
    [Description("The amount in US cents, for sorting across currencies, >= 0.")]
    public long? AmountUsdMinor { get; set; }

    [Description("PerEmployeeMonth (default), PerContractorMonth or PercentOfPayout.")]
    public string? Period { get; set; }

    [Description("Unknown (default), Monthly or Annual.")]
    public string? Billing { get; set; }

    [Display(Name = "Starting price (\"from\")")]
    public bool IsStartingPrice { get; set; }

    [Display(Name = "As stated")]
    [Description("The price as the vendor states it, e.g. \"$599 /mo per employee\".")]
    public string? AsStated { get; set; }

    [Display(Name = "Source URL")]
    [Description("Vendor page that states the price (absolute http(s) URL).")]
    public string? SourceUrl { get; set; }

    [Display(Name = "Verified on")]
    [Description("Date the price was checked (yyyy-MM-dd).")]
    public DateOnly? VerifiedOn { get; set; }
}

/// <summary>A stored price.</summary>
/// <param name="SourceItemId">The import that wrote it; null = entered by hand (imports never overwrite it).</param>
public sealed record PriceRow(
    int Id,
    string Service,
    string? Plan,
    string? CountryCode,
    string Status,
    long? AmountMinor,
    string? Currency,
    long? AmountUsdMinor,
    string Period,
    string Billing,
    bool IsStartingPrice,
    string? AsStated,
    string? SourceUrl,
    DateOnly? VerifiedOn,
    int? SourceItemId);
