using System.Globalization;
using System.Text;
using System.Text.Json;
using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.Api.Features.Site.Dataset;

/// <summary>Dataset metadata shared by the page, its JSON-LD and the download files, and the CSV/JSON builders.</summary>
public static class DatasetFiles
{
    public const string PagePath = "/dataset";
    public const string CsvPath = "/dataset/eor-providers.csv";
    public const string JsonPath = "/dataset/eor-providers.json";
    public const string Name = "EOR Provider dataset: Employer of Record providers compared";
    public const string LicenseUrl = "https://creativecommons.org/licenses/by/4.0/";
    public const string LicenseName = "CC BY 4.0";

    public const string Description =
        "Open dataset of Employer of Record (EOR) providers: the lowest published EOR price per employee per month in USD, " +
        "countries covered, number of owned legal entities, entity model, headquarters country, founding year and services offered. " +
        "Facts come from each provider's own published pricing, coverage and terms pages and from public EOR directories; " +
        "values a provider does not publish are left empty and never estimated. No provider pays for inclusion. " +
        "Free to reuse under CC BY 4.0 with attribution to EOR Provider (eorprovider.com).";

    /// <summary>CSV columns in order, with the description shown on the page (and as schema.org <c>variableMeasured</c>).</summary>
    public static readonly IReadOnlyList<(string Column, string Description)> Columns =
    [
        ("slug", "Stable provider key, used in the provider page URL"),
        ("name", "Provider name"),
        ("website", "Provider's own website"),
        ("provider_page_url", "Provider's page on eorprovider.com, with prices per country and sources"),
        ("eor_price_from_usd_per_month", "Lowest published EOR price, whole USD per employee per month"),
        ("countries_covered", "Countries covered, as claimed by the provider"),
        ("owned_entities", "Number of countries where the provider owns its legal entity"),
        ("entity_model", "OwnedEntities, Partner, Hybrid, Aggregator or Unknown"),
        ("founded_year", "Year the provider was founded"),
        ("headquarters_country_code", "Headquarters country, ISO 3166-1 alpha-2"),
        ("headquarters_country_name", "Headquarters country, English name"),
        ("services", "Services offered, semicolon-separated slugs (e.g. employer-of-record; global-payroll)"),
        ("last_updated", "Date the provider's data last changed (YYYY-MM-DD, UTC)"),
    ];

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    /// <summary>RFC 4180 CSV with a header row, CRLF line ends and a UTF-8 byte order mark (so spreadsheet apps read names correctly).</summary>
    public static byte[] Csv(IReadOnlyList<DatasetRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var inv = CultureInfo.InvariantCulture;
        var csv = new StringBuilder();
        csv.Append(string.Join(',', Columns.Select(c => c.Column))).Append("\r\n");
        foreach (var r in rows)
        {
            string?[] fields =
            [
                r.Slug, r.Name, r.Website, r.ProviderPageUrl,
                r.EorPriceFromUsdPerMonth?.ToString(inv), r.CountriesCovered?.ToString(inv), r.OwnedEntities?.ToString(inv),
                r.EntityModel, r.FoundedYear?.ToString(inv), r.HeadquartersCountryCode, r.HeadquartersCountryName,
                string.Join("; ", r.Services), Display.IsoDate(r.LastUpdated),
            ];
            csv.Append(string.Join(',', fields.Select(Field))).Append("\r\n");
        }

        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(csv.ToString())];
    }

    /// <summary>JSON document: dataset metadata (name, license, source, last updated) and the provider rows.</summary>
    public static byte[] Json(DatasetSnapshot snapshot, SiteSettings site)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(site);
        var document = new DatasetDocument(
            Name,
            Description,
            site.Absolute(PagePath),
            LicenseName,
            LicenseUrl,
            $"{SiteSettings.SiteName} ({site.Absolute("/")})",
            snapshot.LastUpdated is { } updated ? Display.IsoDate(updated) : null,
            snapshot.Rows.Count,
            snapshot.Rows);
        return JsonSerializer.SerializeToUtf8Bytes(document, JsonOptions);
    }

    /// <summary>Quotes a field that holds a comma, quote or line break, and neutralizes a leading formula character (=, +, -, @).</summary>
    private static string Field(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        if (value[0] is '=' or '+' or '-' or '@' && !int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _))
        {
            value = "'" + value;
        }

        return value.AsSpan().IndexOfAny(",\"\r\n") >= 0 ? "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : value;
    }

    private sealed record DatasetDocument(
        string Name,
        string Description,
        string Url,
        string License,
        string LicenseUrl,
        string Source,
        string? LastUpdated,
        int ProviderCount,
        IReadOnlyList<DatasetRow> Providers);
}
