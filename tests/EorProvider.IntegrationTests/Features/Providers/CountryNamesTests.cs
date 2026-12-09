using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using EorProvider.Api.Domain;
using EorProvider.Api.Features.Providers.GetProvider;
using EorProvider.Api.Features.Providers.ListProviders;
using EorProvider.Api.Infrastructure.Database;

namespace EorProvider.IntegrationTests.Features.Providers;

/// <summary>
/// Country names from the <c>Countries</c> table in the API and on the pages.
/// Seed: Gamma (HQ GB; countries US, DE, AX, CI; global, DE and AX prices), Delta (no HQ; country FR),
/// Epsilon (HQ NL, no country rows). Written before the first request (pages are output-cached).
/// </summary>
public sealed partial class CountryNamesTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new();

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(db => db.Providers.AddRange(
            new Provider
            {
                Name = "Gamma EOR",
                Slug = "gamma-eor",
                BasePriceUsd = 599,
                CountriesCovered = 4,
                HeadquartersCountry = "GB",
                Services = [new() { ServiceId = ServiceSeed.Id("employer-of-record") }],
                UpdatedAt = SiteSeed.AlphaUpdated,
                Countries =
                [
                    new ProviderCountry { CountryCode = "US", Coverage = CountryCoverage.OwnedEntity },
                    new ProviderCountry { CountryCode = "DE", Coverage = CountryCoverage.Partner },
                    new ProviderCountry { CountryCode = "AX", Coverage = CountryCoverage.Partner },
                    new ProviderCountry { CountryCode = "CI", Coverage = CountryCoverage.Partner },
                ],
                Prices =
                [
                    Price(null, 59900, "USD"),
                    Price("DE", 69900, "EUR"),
                    Price("AX", 49900, "USD"),
                ],
            },
            new Provider
            {
                Name = "Delta EOR",
                Slug = "delta-eor",
                Services = [new() { ServiceId = ServiceSeed.Id("employer-of-record") }],
                UpdatedAt = SiteSeed.AlphaUpdated,
                Countries = [new ProviderCountry { CountryCode = "FR", Coverage = CountryCoverage.Partner }],
            },
            new Provider
            {
                Name = "Epsilon EOR",
                Slug = "epsilon-eor",
                HeadquartersCountry = "NL",
                Services = [new() { ServiceId = ServiceSeed.Id("employer-of-record") }],
                UpdatedAt = SiteSeed.AlphaUpdated,
            }));
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    // ---- GET /api/providers/{slug} ----

    [Fact]
    public async Task GetProvider_Headquarters_ReturnsCodeAndName()
    {
        var details = await GetDetailsAsync("gamma-eor");

        details.HeadquartersCountry.ShouldBe("GB");
        details.HeadquartersCountryName.ShouldBe("United Kingdom");
    }

    [Fact]
    public async Task GetProvider_NoHeadquarters_ReturnsNullName() =>
        (await GetDetailsAsync("delta-eor")).HeadquartersCountryName.ShouldBeNull();

    [Fact]
    public async Task GetProvider_Countries_AreNamedAndOrderedByNameCultureAware() =>
        (await GetDetailsAsync("gamma-eor")).Countries.ShouldBe(
        [
            new ProviderCountryDetails("AX", "Åland Islands", "Partner"),
            new ProviderCountryDetails("CI", "Côte d’Ivoire", "Partner"),
            new ProviderCountryDetails("DE", "Germany", "Partner"),
            new ProviderCountryDetails("US", "United States", "OwnedEntity"),
        ]);

    [Fact]
    public async Task GetProvider_Prices_GlobalFirstWithNullNameThenByCountryName() =>
        (await GetDetailsAsync("gamma-eor")).Prices.Select(p => (p.CountryCode, p.CountryName)).ShouldBe(
        [
            (null, null),
            ("AX", "Åland Islands"),
            ("DE", "Germany"),
        ]);

    // ---- GET /api/providers ----

    [Fact]
    public async Task ListProviders_Headquarters_ReturnsCodeAndName()
    {
        var list = await _factory.CreateClient().GetFromJsonAsync<ProviderListResponse>(
            new Uri("/api/providers", UriKind.Relative), TestContext.Current.CancellationToken);

        var items = list.ShouldNotBeNull().Items.ToDictionary(p => p.Name);
        (items["Gamma EOR"].HeadquartersCountry, items["Gamma EOR"].HeadquartersCountryName).ShouldBe(("GB", "United Kingdom"));
        (items["Epsilon EOR"].HeadquartersCountry, items["Epsilon EOR"].HeadquartersCountryName).ShouldBe(("NL", "Netherlands"));
        items["Delta EOR"].HeadquartersCountryName.ShouldBeNull();
    }

    // ---- provider page ----

    [Fact]
    public async Task ProviderPage_Headquarters_ShowsNameInFactsAndLead()
    {
        var html = WebUtility.HtmlDecode(await GetHtmlAsync("/providers/gamma-eor"));

        html.ShouldContain("<dt>Headquarters</dt>\n        <dd>United Kingdom</dd>");
        html.ShouldContain("headquartered in the United Kingdom.");
    }

    [Fact]
    public async Task ProviderPage_Prices_ShowGlobalAndCountryNames()
    {
        var html = WebUtility.HtmlDecode(await GetHtmlAsync("/providers/gamma-eor"));

        // The Countries cell spans several lines (it can hold a <details> list), so allow whitespace around the name.
        CellTexts().Matches(html).Select(m => m.Groups[1].Value).ShouldBe(["Global", "Åland Islands", "Germany"]);
    }

    [Fact]
    public async Task ProviderPage_CountryList_ShowsNamesOrderedByName()
    {
        var html = WebUtility.HtmlDecode(await GetHtmlAsync("/providers/gamma-eor"));

        CountryListItems().Matches(html).Select(m => m.Groups[1].Value).ShouldBe(
            ["Åland Islands", "Côte d’Ivoire", "Germany", "United States"]);
    }

    // ---- listing page ----

    [Fact]
    public async Task ListingPage_CountrySelect_ListsOnlyCountriesWithProviderRowsByName()
    {
        var options = CountryOptions(await GetHtmlAsync("/"));

        options.Select(o => (o.Value, o.Label)).ShouldBe(
        [
            ("", "Any country"),
            ("AX", "Åland Islands"),
            ("CI", "Côte d’Ivoire"),
            ("FR", "France"),
            ("DE", "Germany"),
            ("US", "United States"),
        ]);
        options.ShouldNotContain(o => o.Selected);
    }

    [Theory]
    [InlineData("DE")]
    [InlineData("de")]
    public async Task ListingPage_CountryFilter_SelectsThatOptionOnly(string country)
    {
        var options = CountryOptions(await GetHtmlAsync($"/?country={country}"));

        options.Where(o => o.Selected).Select(o => o.Value).ShouldBe(["DE"]);
        options.Count.ShouldBe(6);
    }

    [Fact]
    public async Task ListingPage_CountryListNotInOptions_KeepsItAsExtraSelectedOption()
    {
        var options = CountryOptions(await GetHtmlAsync("/?country=US,DE"));

        options.Where(o => o.Selected).Select(o => o.Value).ShouldBe(["US,DE"]);
        options.Count.ShouldBe(7);
    }

    [Fact]
    public async Task ListingPage_Headquarters_ShowsName()
    {
        var hq = Html.CellTexts(await GetHtmlAsync("/"), "HQ");

        hq.ShouldContain("United Kingdom");
        hq.ShouldContain("Netherlands");
        hq.ShouldContain("—"); // Delta has no headquarters
    }

    // ---- helpers ----

    /// <summary>Single-name pricing Countries cells: whitespace-only before and after the text, no nested tags.</summary>
    [GeneratedRegex(@"<td>\s+([^<\s][^<]*?)\s+</td>")]
    private static partial Regex CellTexts();

    private static ProviderPrice Price(string? country, long amountMinor, string currency) => new()
    {
        Service = ServiceKind.Eor,
        CountryCode = country,
        Status = PriceStatus.Published,
        AmountMinor = amountMinor,
        Currency = currency,
        AmountUsdMinor = currency == "USD" ? amountMinor : null,
        Period = PricePeriod.PerEmployeeMonth,
        Billing = BillingCycle.Monthly,
    };

    private async Task<ProviderDetails> GetDetailsAsync(string slug)
    {
        var details = await _factory.CreateClient().GetFromJsonAsync<ProviderDetails>(
            new Uri($"/api/providers/{slug}", UriKind.Relative), TestContext.Current.CancellationToken);
        return details.ShouldNotBeNull();
    }

    private async Task<string> GetHtmlAsync(string url)
    {
        var response = await _factory.CreateClient().GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }

    private static List<(string Value, string Label, bool Selected)> CountryOptions(string html)
    {
        var select = CountrySelect().Match(html);
        select.Success.ShouldBeTrue("page has no country <select>");
        return Option().Matches(select.Groups[1].Value)
            .Select(m => (
                WebUtility.HtmlDecode(m.Groups["value"].Value),
                WebUtility.HtmlDecode(m.Groups["label"].Value),
                m.Groups["attrs"].Value.Contains("selected", StringComparison.Ordinal)))
            .ToList();
    }

    [GeneratedRegex("<select[^>]*id=\"f-country\"[^>]*>(.*?)</select>", RegexOptions.Singleline)]
    private static partial Regex CountrySelect();

    [GeneratedRegex("<option value=\"(?<value>[^\"]*)\"(?<attrs>[^>]*)>(?<label>[^<]*)</option>")]
    private static partial Regex Option();

    [GeneratedRegex("<li>([^<]+?) <span class=\"text-body-secondary\">")]
    private static partial Regex CountryListItems();
}
