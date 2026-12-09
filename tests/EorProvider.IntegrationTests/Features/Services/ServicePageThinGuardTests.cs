using System.Net;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;

namespace EorProvider.IntegrationTests.Features.Services;

/// <summary>
/// The thin-page guard counts only providers whose own page is indexable (a base price or a country count), while the page still
/// lists every provider with the service. Seed (before the first request; pages are output-cached):
/// <list type="bullet">
/// <item>Thin A/B/C (thin-a, thin-b, thin-c): PEO + COR + global payroll, no base price and no country count (own pages noindex).
/// PEO global prices: Thin A $100, Thin B $150, Thin C none.</item>
/// <item>Full A (full-a, 10 countries) and Full B (full-b, base price $500): COR + global payroll.</item>
/// <item>Full C (full-c, 20 countries): global payroll only.</item>
/// </list>
/// So: PEO 3 providers, 0 indexable (noindex); COR 5 providers, 2 indexable (noindex); global payroll 6 providers, 3 indexable (indexed).
/// </summary>
public sealed partial class ServicePageThinGuardTests : IAsyncLifetime
{
    private const string Base = "https://eorprovider.com";
    private const string IndexRobots = "index, follow, max-snippet:-1, max-image-preview:large";

    private static readonly XNamespace Ns = "http://www.sitemaps.org/schemas/sitemap/0.9";
    private static readonly DateTimeOffset Updated = new(2026, 11, 10, 10, 0, 0, TimeSpan.Zero);

    private readonly ApiFactory _factory = new();

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(db => db.Providers.AddRange(
            Provider("Thin A", "thin-a", null, null, [Peo(10000)], "peo", "contractor-of-record", "global-payroll"),
            Provider("Thin B", "thin-b", null, null, [Peo(15000)], "peo", "contractor-of-record", "global-payroll"),
            Provider("Thin C", "thin-c", null, null, [], "peo", "contractor-of-record", "global-payroll"),
            Provider("Full A", "full-a", null, 10, [], "contractor-of-record", "global-payroll"),
            Provider("Full B", "full-b", 500, null, [], "contractor-of-record", "global-payroll"),
            Provider("Full C", "full-c", null, 20, [], "global-payroll")));
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    // ---- only thin providers ----

    [Fact]
    public async Task Get_ThreeThinProviders_IsNoindex() =>
        Html.Robots(await GetOkAsync("/services/peo")).ShouldBe("noindex, follow");

    [Fact]
    public async Task Get_ThreeThinProviders_TableListsAllOfThem() =>
        RowLinks(await GetOkAsync("/services/peo")).ShouldBe(["/providers/thin-a", "/providers/thin-b", "/providers/thin-c"]);

    [Fact]
    public async Task Get_ThreeThinProviders_ItemListHasAllOfThem()
    {
        using var jsonLd = Html.JsonLd(await GetOkAsync("/services/peo"));

        var list = Html.Nodes(jsonLd, "ItemList").ShouldHaveSingleItem();

        list.GetProperty("numberOfItems").GetInt32().ShouldBe(3);
        list.GetProperty("itemListElement").GetArrayLength().ShouldBe(3);
    }

    [Fact]
    public async Task Get_ThreeThinProviders_LeadAndCaptionCountAllProviders()
    {
        var html = WebUtility.HtmlDecode(await GetOkAsync("/services/peo"));

        Lead().Match(html).Groups[1].Value.ShouldStartWith(
            "3 providers list PEO (professional employer organization); the 2 that publish a price charge from $100 to $150 per employee per month");
        html.ShouldContain("<caption>3 providers listing PEO (professional employer organization),");
    }

    // ---- indexable providers among thin ones ----

    [Fact]
    public async Task Get_TwoIndexableAmongThin_IsNoindex() =>
        Html.Robots(await GetOkAsync("/services/contractor-of-record")).ShouldBe("noindex, follow");

    [Fact]
    public async Task Get_TwoIndexableAmongThin_TableListsAllFive() =>
        RowLinks(await GetOkAsync("/services/contractor-of-record")).Count.ShouldBe(5);

    [Fact]
    public async Task Get_ThreeIndexableAmongThin_IsIndexable() =>
        Html.Robots(await GetOkAsync("/services/global-payroll")).ShouldBe(IndexRobots);

    [Fact]
    public async Task Get_ThreeIndexableAmongThin_LeadCountsAllSix() =>
        Lead().Match(await GetOkAsync("/services/global-payroll")).Groups[1].Value.ShouldStartWith("6 providers list global payroll;");

    // ---- sitemap and llms.txt ----

    [Fact]
    public async Task Sitemap_Get_ListsOnlyServiceWithThreeIndexableProviders()
    {
        var xml = await GetStringAsync("/sitemap.xml");

        var services = XDocument.Parse(xml).Descendants(Ns + "loc").Select(l => l.Value).Where(l => l.Contains("/services/", StringComparison.Ordinal));

        services.ShouldBe([$"{Base}/services/global-payroll"]);
    }

    [Fact]
    public async Task LlmsTxt_Get_ListsOnlyServiceWithThreeIndexableProviders()
    {
        var text = await GetStringAsync("/llms.txt");

        text.ShouldContain($"- [Global payroll providers]({Base}/services/global-payroll): 6 providers, prices not published\n");
        text.ShouldNotContain("/services/peo");
        text.ShouldNotContain("/services/contractor-of-record");
    }

    // ---- helpers ----

    private static Provider Provider(string name, string slug, int? basePrice, int? countries, List<ProviderPrice> prices, params string[] services) =>
        new()
        {
            Name = name,
            Slug = slug,
            BasePriceUsd = basePrice,
            CountriesCovered = countries,
            Services = services.Select(s => new ProviderService { ServiceId = ServiceSeed.Id(s) }).ToList(),
            Prices = prices,
            UpdatedAt = Updated,
        };

    private static ProviderPrice Peo(long usdMinor) =>
        new()
        {
            Service = ServiceKind.Peo,
            Status = PriceStatus.Published,
            AmountMinor = usdMinor,
            Currency = "USD",
            AmountUsdMinor = usdMinor,
            Period = PricePeriod.PerEmployeeMonth,
        };

    private Task<string> GetStringAsync(string url) =>
        _factory.CreateClient().GetStringAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);

    private async Task<string> GetOkAsync(string url)
    {
        var response = await _factory.CreateClient().GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, html);
        return html;
    }

    private static List<string> RowLinks(string html)
    {
        var start = html.IndexOf("<tbody", StringComparison.Ordinal);
        start.ShouldBeGreaterThanOrEqualTo(0, "no <tbody");
        var table = html[start..html.IndexOf("</tbody>", start, StringComparison.Ordinal)];
        return RowLink().Matches(table).Select(m => m.Groups[1].Value).ToList();
    }

    [GeneratedRegex("<p class=\"lead page-lead\">([^<]*)</p>")]
    private static partial Regex Lead();

    [GeneratedRegex("<th scope=\"row\"[^>]*>\\s*<a href=\"([^\"]+)\"")]
    private static partial Regex RowLink();
}
