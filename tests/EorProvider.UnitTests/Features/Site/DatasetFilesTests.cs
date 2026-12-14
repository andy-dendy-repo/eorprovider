using System.Text;
using System.Text.Json;
using EorProvider.Api.Features.Site.Dataset;
using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.UnitTests.Features.Site;

public sealed class DatasetFilesTests
{
    private static readonly DatasetRow Deel = new(
        "deel", "Deel", "https://deel.example", "https://eorprovider.com/providers/deel", 599, 150, 120, "OwnedEntities", 2019, "US",
        "United States", ["employer-of-record", "global-payroll"], new DateOnly(2026, 12, 8));

    private static readonly DatasetRow Bare = new(
        null, "Bare", null, null, null, null, null, "Unknown", null, null, null, [], new DateOnly(2026, 12, 1));

    private static string[] Lines(byte[] csv) =>
        Encoding.UTF8.GetString(csv.AsSpan(3)).Split("\r\n");

    [Fact]
    public void Csv_Always_StartsWithUtf8ByteOrderMark() =>
        DatasetFiles.Csv([]).Take(3).ShouldBe(Encoding.UTF8.GetPreamble());

    [Fact]
    public void Csv_Always_HasHeaderRowInColumnOrder() =>
        Lines(DatasetFiles.Csv([]))[0].ShouldBe(
            "slug,name,website,provider_page_url,eor_price_from_usd_per_month,countries_covered,owned_entities,entity_model," +
            "founded_year,headquarters_country_code,headquarters_country_name,services,last_updated");

    [Fact]
    public void Csv_Row_WritesValuesAndJoinsServicesWithSemicolons() =>
        Lines(DatasetFiles.Csv([Deel]))[1].ShouldBe(
            "deel,Deel,https://deel.example,https://eorprovider.com/providers/deel,599,150,120,OwnedEntities,2019,US,United States," +
            "employer-of-record; global-payroll,2026-12-08");

    [Fact]
    public void Csv_MissingValues_AreEmptyFields() =>
        Lines(DatasetFiles.Csv([Bare]))[1].ShouldBe(",Bare,,,,,,Unknown,,,,,2026-12-01");

    [Fact]
    public void Csv_Rows_EndWithCrLf() =>
        Encoding.UTF8.GetString(DatasetFiles.Csv([Deel, Bare])).ShouldEndWith("2026-12-01\r\n");

    [Theory]
    [InlineData("Acme, Inc.", "\"Acme, Inc.\"")]
    [InlineData("The \"Best\" EOR", "\"The \"\"Best\"\" EOR\"")]
    [InlineData("Line\nBreak", "\"Line\nBreak\"")]
    [InlineData("=HYPERLINK(1)", "'=HYPERLINK(1)")]
    [InlineData("@risk", "'@risk")]
    public void Csv_Name_IsQuotedOrNeutralized(string name, string expected) =>
        Encoding.UTF8.GetString(DatasetFiles.Csv([Bare with { Name = name }])).ShouldContain("\r\n," + expected + ",,,");

    [Fact]
    public void Json_Always_HasMetadataAndRows()
    {
        var site = new SiteSettings(null);
        using var json = JsonDocument.Parse(DatasetFiles.Json(new DatasetSnapshot([Deel, Bare], new DateOnly(2026, 12, 8)), site));
        var root = json.RootElement;

        root.GetProperty("url").GetString().ShouldBe("https://eorprovider.com/dataset");
        root.GetProperty("license").GetString().ShouldBe("CC BY 4.0");
        root.GetProperty("licenseUrl").GetString().ShouldBe("https://creativecommons.org/licenses/by/4.0/");
        root.GetProperty("source").GetString().ShouldBe("EOR Provider (https://eorprovider.com/)");
        root.GetProperty("lastUpdated").GetString().ShouldBe("2026-12-08");
        root.GetProperty("providerCount").GetInt32().ShouldBe(2);
        var first = root.GetProperty("providers")[0];
        first.GetProperty("eorPriceFromUsdPerMonth").GetInt32().ShouldBe(599);
        first.GetProperty("services").EnumerateArray().Select(s => s.GetString()).ShouldBe(["employer-of-record", "global-payroll"]);
        first.GetProperty("lastUpdated").GetString().ShouldBe("2026-12-08");
    }

    [Fact]
    public void Json_NoProviders_HasNullLastUpdated()
    {
        using var json = JsonDocument.Parse(DatasetFiles.Json(new DatasetSnapshot([], null), new SiteSettings(null)));

        json.RootElement.GetProperty("lastUpdated").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public void Columns_DescriptionIsBetween50And5000Characters() =>
        // Google Dataset Search requires a 50-5000 character description.
        DatasetFiles.Description.Length.ShouldBeInRange(50, 5000);
}
