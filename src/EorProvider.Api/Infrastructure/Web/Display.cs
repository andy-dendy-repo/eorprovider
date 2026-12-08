using System.Globalization;
using EorProvider.Api.Infrastructure.Database.Entities;

namespace EorProvider.Api.Infrastructure.Web;

/// <summary>Human-readable labels shared by pages and text endpoints, so a value reads the same everywhere.</summary>
public static class Display
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    /// <summary>English country name for an ISO 3166-1 alpha-2 code; falls back to the code.</summary>
    public static string Country(string code)
    {
        ArgumentNullException.ThrowIfNull(code);
        if (code.Length != 2 || !char.IsAsciiLetter(code[0]) || !char.IsAsciiLetter(code[1]))
        {
            return code;
        }

        try
        {
            return new RegionInfo(code.ToUpperInvariant()).EnglishName;
        }
        catch (ArgumentException)
        {
            return code.ToUpperInvariant();
        }
    }

    /// <summary>Label for an entity model name (as returned by the API); null for Unknown or an unknown name.</summary>
    public static string? EntityModelLabel(string? name) =>
        Enum.TryParse<EntityModel>(name, ignoreCase: false, out var model) && Enum.IsDefined(model) ? EntityModelLabel(model) : null;

    public static string? EntityModelLabel(EntityModel model) => model switch
    {
        EntityModel.OwnedEntities => "Owned entities",
        EntityModel.Partner => "Partner network",
        EntityModel.Hybrid => "Hybrid",
        EntityModel.Aggregator => "Aggregator",
        _ => null,
    };

    /// <summary>Label for a <see cref="ProviderServices"/> or <see cref="ServiceKind"/> name; unknown names are returned as is.</summary>
    public static string ServiceLabel(string name) => name switch
    {
        nameof(ProviderServices.Eor) => "EOR",
        nameof(ProviderServices.ContractorOfRecord) => "Contractor of record",
        nameof(ProviderServices.ContractorManagement) => "Contractor management",
        nameof(ProviderServices.GlobalPayroll) => "Global payroll",
        nameof(ProviderServices.Peo) => "PEO",
        nameof(ProviderServices.VisaSponsorship) => "Visa sponsorship",
        _ => name,
    };

    /// <summary>Whole US dollars, e.g. <c>$1,200</c>.</summary>
    public static string Usd(int amount) => "$" + amount.ToString("N0", Invariant);

    /// <summary>Visible date, e.g. <c>8 Dec 2026</c>.</summary>
    public static string Date(DateOnly date) => date.ToString("d MMM yyyy", Invariant);

    /// <summary>Machine date for <c>&lt;time datetime&gt;</c>, sitemaps and JSON-LD, e.g. <c>2026-12-08</c>.</summary>
    public static string IsoDate(DateOnly date) => date.ToString("yyyy-MM-dd", Invariant);

    /// <summary>UTC calendar date of a timestamp.</summary>
    public static DateOnly UtcDate(DateTimeOffset value) => DateOnly.FromDateTime(value.UtcDateTime);

    /// <summary>The URL when it is an absolute http(s) URL, else null (never render other schemes as links).</summary>
    public static string? HttpUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            ? url
            : null;
}
