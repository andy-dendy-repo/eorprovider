namespace EorProvider.Api.Domain;

/// <summary>A price. Natural key: provider + service + country + plan. Money is in minor units (SQLite cannot sort decimals).</summary>
public sealed class ProviderPrice : IProviderFact
{
    public int Id { get; set; }
    public int ProviderId { get; set; }
    public string? SourceUrl { get; set; }
    public DateOnly? VerifiedOn { get; set; }
    public int? SourceItemId { get; set; }
    public SourceItem? SourceItem { get; set; }

    public ServiceKind Service { get; set; }
    /// <summary>E.g. "Core", "Growth".</summary>
    public string? Plan { get; set; }
    /// <summary>ISO 3166-1 alpha-2 (references <see cref="Domain.Country.Code"/>); null = global "from" price.</summary>
    public string? CountryCode { get; set; }
    public Country? Country { get; set; }
    public PriceStatus Status { get; set; }
    /// <summary>59900 = 599.00 in <see cref="Currency"/>.</summary>
    public long? AmountMinor { get; set; }
    /// <summary>ISO 4217.</summary>
    public string? Currency { get; set; }
    /// <summary>US cents, for sorting across currencies.</summary>
    public long? AmountUsdMinor { get; set; }
    public PricePeriod Period { get; set; }
    public BillingCycle Billing { get; set; }
    /// <summary>"from $599".</summary>
    public bool IsStartingPrice { get; set; }
    /// <summary>The price as the vendor states it, e.g. "$599 /mo per employee".</summary>
    public string? AsStated { get; set; }
}

public enum ServiceKind { Eor, ContractorOfRecord, ContractorManagement, GlobalPayroll, Peo }

public enum PriceStatus { Published, QuoteOnly, NotDisclosed }

public enum PricePeriod { PerEmployeeMonth, PerContractorMonth, PercentOfPayout }

public enum BillingCycle { Unknown, Monthly, Annual }
