using System.Net;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using EorProvider.Api.Domain;
using EorProvider.Api.Features.Services.GetService;
using EorProvider.Api.Infrastructure.Database;

namespace EorProvider.IntegrationTests.Features.Services;

/// <summary>
/// The service pages at <c>/services/{slug}</c> and their entries in the layout, sitemap and llms.txt.
/// Seed (before the first request; pages are output-cached):
/// <list type="bullet">
/// <item>Cora (cora): EOR + COR + global payroll + PEO, owned entities, 50 countries, updated 2026-11-01. Base EOR price $599 and an
/// EOR global row of $598.50 (rounds up to $599: matches, so its as-stated text and date show). COR global USD $100; also cheaper
/// rows that must not count: COR country price (DE), COR quote-only, COR percent of payout. PEO global $120.</item>
/// <item>Corb (corb): EOR + COR + global payroll + PEO, partner, updated 2026-11-20. Base EOR price $450 but an EOR row of $500 (does not
/// match: $450 shows without as-stated text). COR global €200 converted to 230.50 USD ($231); also a GBP row without a USD amount.</item>
/// <item>Corc (corc): EOR + COR + global payroll, hybrid, updated 2026-10-05. Base EOR price $300, no EOR rows. COR global USD $400
/// with no converted amount and no as-stated text, checked 2026-10-01 (date-only cell).</item>
/// <item>Cord (cord): EOR + COR, no base price, updated 2026-11-03. One EOR global row of $200 that must not count (the listing shows
/// "Not published").</item>
/// <item>Hidden COR: no slug, COR $10, updated 2026-12-01: not shown and not in any number.</item>
/// <item>Hris Only (hris-only): HRIS only.</item>
/// <item>Editor order (<c>SortOrder</c>): Cord 1, Corb 2, the rest unset (then by name), so every service page lists Cord, Corb,
/// Cora, Corc: neither name nor price order.</item>
/// </list>
/// So: EOR 4 providers (3 priced by base price: $300/$450/$599), COR 4 (3 priced: $100/$231/$400), global payroll 3 (none priced,
/// although all have a base price), PEO 2 (1 priced: $120; thin: noindex).
/// </summary>
public sealed partial class ServicePageTests : IAsyncLifetime
{
    private const string Base = "https://eorprovider.com";

    private static readonly XNamespace Ns = "http://www.sitemaps.org/schemas/sitemap/0.9";

    private readonly ApiFactory _factory = new();

    public static TheoryData<string> PageSlugs() => new(ServicePages.All.Select(p => p.Slug));

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(db => db.Providers.AddRange(
            new Provider
            {
                Name = "Cora",
                Slug = "cora",
                EntityModel = EntityModel.OwnedEntities,
                CountriesCovered = 50,
                BasePriceUsd = 599,
                Services = Services("employer-of-record", "contractor-of-record", "global-payroll", "peo"),
                UpdatedAt = Date(2026, 11, 1),
                Prices =
                [
                    Price(ServiceKind.ContractorOfRecord, 10000, "USD", 10000, asStated: "$100 per contractor/month"),
                    Price(ServiceKind.ContractorOfRecord, 5000, "USD", 5000, country: "DE"),
                    Price(ServiceKind.ContractorOfRecord, 1000, "USD", 1000, status: PriceStatus.QuoteOnly, plan: "Quote"),
                    Price(ServiceKind.ContractorOfRecord, 100, "USD", 100, period: PricePeriod.PercentOfPayout, plan: "Payout"),
                    Price(ServiceKind.Eor, 59850, "USD", 59850, period: PricePeriod.PerEmployeeMonth, asStated: "$598.50 per employee/month", verifiedOn: new DateOnly(2026, 10, 30)),
                    Price(ServiceKind.Peo, 12000, "USD", 12000, period: PricePeriod.PerEmployeeMonth, asStated: "$120 per employee/month"),
                ],
            },
            new Provider
            {
                Name = "Corb",
                Slug = "corb",
                SortOrder = 2,
                EntityModel = EntityModel.Partner,
                BasePriceUsd = 450,
                Services = Services("employer-of-record", "contractor-of-record", "global-payroll", "peo"),
                UpdatedAt = Date(2026, 11, 20),
                Prices =
                [
                    Price(ServiceKind.ContractorOfRecord, 20000, "EUR", 23050, asStated: "€200 per contractor/month"),
                    Price(ServiceKind.ContractorOfRecord, 100, "GBP", null, plan: "Lite"),
                    Price(ServiceKind.Eor, 50000, "USD", 50000, period: PricePeriod.PerEmployeeMonth, asStated: "$500 per employee/month", verifiedOn: new DateOnly(2026, 11, 2)),
                ],
            },
            new Provider
            {
                Name = "Corc",
                Slug = "corc",
                EntityModel = EntityModel.Hybrid,
                BasePriceUsd = 300,
                Services = Services("employer-of-record", "contractor-of-record", "global-payroll"),
                UpdatedAt = Date(2026, 10, 5),
                Prices = [Price(ServiceKind.ContractorOfRecord, 40000, "USD", null, verifiedOn: new DateOnly(2026, 10, 1))],
            },
            new Provider
            {
                Name = "Cord",
                Slug = "cord",
                SortOrder = 1,
                Services = Services("employer-of-record", "contractor-of-record"),
                UpdatedAt = Date(2026, 11, 3),
                Prices = [Price(ServiceKind.Eor, 20000, "USD", 20000, period: PricePeriod.PerEmployeeMonth, asStated: "$200 per employee/month")],
            },
            new Provider
            {
                Name = "Hidden COR",
                Services = Services("contractor-of-record"),
                UpdatedAt = Date(2026, 12, 1),
                Prices = [Price(ServiceKind.ContractorOfRecord, 1000, "USD", 1000)],
            },
            new Provider
            {
                Name = "Hris Only",
                Slug = "hris-only",
                Services = Services("hris"),
                UpdatedAt = Date(2026, 11, 2),
            }));
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    // ---- every page ----

    [Theory]
    [MemberData(nameof(PageSlugs))]
    public async Task Get_ServicePage_HasOneH1TitleAndCanonical(string slug)
    {
        var html = await GetOkAsync($"/services/{slug}");

        Html.H1Count(html).ShouldBe(1);
        Html.Canonical(html).ShouldBe($"{Base}/services/{slug}");
        var title = Title().Match(html).Groups[1].Value;
        title.Length.ShouldBeInRange(1, 65);
        title.ShouldMatch(@"^.+ \(\d{4}\): \d+ (providers )?compared");
    }

    [Fact]
    public async Task Get_EmployerOfRecord_TitleLeadsWithPriceAndLowestPrice()
    {
        var title = Title().Match(await GetOkAsync("/services/employer-of-record")).Groups[1].Value;

        title.ShouldStartWith("Employer of Record pricing (", Case.Sensitive);
        title.ShouldEndWith("): 4 compared, from $300/employee", Case.Sensitive);
    }

    [Fact]
    public async Task Get_EmployerOfRecord_MetaDescriptionIsPriceFirst() =>
        WebUtility.HtmlDecode(await GetOkAsync("/services/employer-of-record")).ShouldContain(
            "<meta name=\"description\" content=\"Employer of Record pricing: $300-$599 per employee per month, median $450 "
            + "(3 of 4 providers publish a price). No paid placements. Data checked 20 Nov 2026.\"", Case.Sensitive);

    [Fact]
    public async Task Get_GlobalPayrollWithoutPrices_TitleSaysProvidersCompared()
    {
        var title = Title().Match(await GetOkAsync("/services/global-payroll")).Groups[1].Value;

        title.ShouldStartWith("Global payroll pricing (", Case.Sensitive);
        title.ShouldEndWith("): 3 providers compared", Case.Sensitive); // 66 characters with the site name
    }

    [Theory]
    [MemberData(nameof(PageSlugs))]
    public async Task Get_ServicePage_CanonicalIgnoresQuery(string slug) =>
        Html.Canonical(await GetOkAsync($"/services/{slug}?utm_source=x")).ShouldBe($"{Base}/services/{slug}");

    [Theory]
    [MemberData(nameof(PageSlugs))]
    public async Task Get_ServicePage_FaqJsonLdMatchesVisibleQuestionsAndAnswers(string slug)
    {
        var html = await GetOkAsync($"/services/{slug}");
        using var jsonLd = Html.JsonLd(html);

        var faq = Html.Nodes(jsonLd, "FAQPage").ShouldHaveSingleItem().GetProperty("mainEntity").EnumerateArray()
            .Select(q => (q.GetProperty("name").GetString(), q.GetProperty("acceptedAnswer").GetProperty("text").GetString()))
            .ToList();
        var visible = FaqEntries().Matches(WebUtility.HtmlDecode(Section(html, "faq")))
            .Select(m => ((string?)m.Groups[1].Value, (string?)m.Groups[2].Value))
            .ToList();

        faq.Count.ShouldBeInRange(4, 5);
        faq.ShouldBe(visible);
    }

    [Theory]
    [MemberData(nameof(PageSlugs))]
    public async Task Get_ServicePage_ItemListMatchesTableRows(string slug)
    {
        var html = await GetOkAsync($"/services/{slug}");
        using var jsonLd = Html.JsonLd(html);

        var items = Html.Nodes(jsonLd, "ItemList").ShouldHaveSingleItem().GetProperty("itemListElement").EnumerateArray()
            .Select(i => i.GetProperty("url").GetString()!.Replace(Base, string.Empty, StringComparison.Ordinal))
            .ToList();

        items.ShouldBe(RowLinks(html));
    }

    [Theory]
    [MemberData(nameof(PageSlugs))]
    public async Task Get_ServicePage_LinksToListingFilteredByService(string slug) =>
        (await GetOkAsync($"/services/{slug}")).ShouldContain($"href=\"/?service={slug}\"");

    // ---- numbers ----

    [Fact]
    public async Task Get_ContractorOfRecord_LeadUsesOnlyComparablePrices()
    {
        var html = WebUtility.HtmlDecode(await GetOkAsync("/services/contractor-of-record"));

        Lead().Match(html).Groups[1].Value.ShouldBe(
            "4 providers list contractor of record (COR); the 3 that publish a price charge from $100 to $400 per contractor per month "
            + "(median $231). Data checked 20 Nov 2026.");
    }

    [Fact]
    public async Task Get_ContractorOfRecord_RowsInEditorOrderNotByPrice()
    {
        var html = await GetOkAsync("/services/contractor-of-record");

        RowLinks(html).ShouldBe(["/providers/cord", "/providers/corb", "/providers/cora", "/providers/corc"]);
        PriceCells().Matches(Table(html)).Select(m => m.Groups[1].Value.Trim()).ShouldBe(["Not published", "$231", "$100", "$400"]);
    }

    [Fact]
    public async Task Get_ContractorOfRecord_ShowsPriceAsStated() =>
        WebUtility.HtmlDecode(Table(await GetOkAsync("/services/contractor-of-record"))).ShouldContain("€200 per contractor/month");

    [Fact]
    public async Task Get_ProviderWithoutSlug_IsNotListed()
    {
        var html = await GetOkAsync("/services/contractor-of-record");

        html.ShouldNotContain("Hidden COR");
        html.ShouldNotContain("$10 ");
    }

    // ---- EOR: base price per provider, as on the listing ----

    [Fact]
    public async Task Get_EmployerOfRecord_LeadUsesBasePrices() =>
        Lead().Match(WebUtility.HtmlDecode(await GetOkAsync("/services/employer-of-record"))).Groups[1].Value.ShouldBe(
            "4 providers list employer of record (EOR); the 3 that publish a price charge from $300 to $599 per employee per month "
            + "(median $450). Data checked 20 Nov 2026.");

    [Fact]
    public async Task Get_EmployerOfRecord_RowsInEditorOrderNotByPrice()
    {
        var html = await GetOkAsync("/services/employer-of-record");

        RowLinks(html).ShouldBe(["/providers/cord", "/providers/corb", "/providers/cora", "/providers/corc"]);
        PriceCells().Matches(Table(html)).Select(m => m.Groups[1].Value.Trim()).ShouldBe(["Not published", "$450", "$599", "$300"]);
    }

    [Theory]
    [InlineData("?sort=price")]
    [InlineData("?sort=-name")]
    public async Task Get_EmployerOfRecordWithSortQuery_IgnoresIt(string query)
    {
        var html = await GetOkAsync("/services/employer-of-record" + query);

        RowLinks(html).ShouldBe(["/providers/cord", "/providers/corb", "/providers/cora", "/providers/corc"]);
        Html.Canonical(html).ShouldBe($"{Base}/services/employer-of-record");
    }

    [Theory]
    [InlineData("employer-of-record")]
    [InlineData("contractor-of-record")]
    [InlineData("global-payroll")]
    [InlineData("peo")]
    public async Task Get_ServicePage_CaptionSaysEditorsSetTheOrder(string slug)
    {
        var caption = Html.Slice(await GetOkAsync($"/services/{slug}"), "<caption>", "</caption>");

        caption.ShouldEndWith(", in the order set by the EOR Provider editors</caption>", Case.Sensitive);
        caption.ShouldNotContain("price", Case.Insensitive);
    }

    [Theory]
    [MemberData(nameof(PageSlugs))]
    public async Task Get_ServicePage_ProvidersHeadingSaysPublishedPrices(string slug)
    {
        var html = await GetOkAsync($"/services/{slug}");

        Regex.IsMatch(html, "<h2 id=\"providers\">[^<]+ and published prices</h2>").ShouldBeTrue();
        html.ShouldNotContain("by published price", Case.Insensitive);
    }

    [Fact]
    public async Task Get_ServicePage_DoesNotRevealSortOrder() =>
        (await GetOkAsync("/services/employer-of-record")).ShouldNotContain("sortOrder", Case.Insensitive);

    [Fact]
    public async Task Get_EmployerOfRecord_BasePriceWithoutRows_ShowsPriceAndNoAsStated() =>
        (await EorRowsAsync())["/providers/corc"].ShouldBe(("$300", "—"));

    [Fact]
    public async Task Get_EmployerOfRecord_MatchingRow_ShowsItsAsStatedTextAndCheckDate() =>
        (await EorRowsAsync())["/providers/cora"].ShouldBe(("$599", "$598.50 per employee/month (checked 30 Oct 2026)"));

    [Fact]
    public async Task Get_EmployerOfRecord_MatchingRow_CheckDateIsTimeElement() =>
        Table(await GetOkAsync("/services/employer-of-record"))
            .ShouldContain("$598.50 per employee/month (checked <time datetime=\"2026-10-30\">30 Oct 2026</time>)", Case.Sensitive);

    [Fact]
    public async Task Get_PriceWithDateButNoAsStated_ShowsCheckedDateOnly()
    {
        (await RowsAsync("/services/contractor-of-record"))["/providers/corc"].ShouldBe(("$400", "Checked 1 Oct 2026"));
        Table(await GetOkAsync("/services/contractor-of-record"))
            .ShouldContain("Checked <time datetime=\"2026-10-01\">1 Oct 2026</time>", Case.Sensitive);
    }

    [Fact]
    public async Task Get_PriceWithAsStatedButNoDate_ShowsTextWithoutChecked() =>
        (await RowsAsync("/services/contractor-of-record"))["/providers/corb"].AsStated.ShouldBe("€200 per contractor/month");

    [Fact]
    public async Task Get_NonMatchingRowWithDate_ShowsNoCheckDate() =>
        (await EorRowsAsync())["/providers/corb"].AsStated.ShouldNotContain("checked");

    [Fact]
    public async Task Get_EmployerOfRecord_NonMatchingRow_ShowsBasePriceWithoutAsStated() =>
        (await EorRowsAsync())["/providers/corb"].ShouldBe(("$450", "—"));

    [Fact]
    public async Task Get_EmployerOfRecord_RowWithoutBasePrice_IsNotPublished() =>
        (await EorRowsAsync())["/providers/cord"].ShouldBe(("Not published", "—"));

    [Fact]
    public async Task GetServiceQuery_EmployerOfRecord_TakesDateOnlyFromMatchingRow()
    {
        var page = ServicePages.Find("employer-of-record")!;

        var details = await _factory.QueryAsync(db => GetServiceQuery.HandleAsync(db, page, TestContext.Current.CancellationToken));

        details.Providers.Select(p => (p.Slug, p.PriceUsd, p.PriceAsStated, p.PriceCheckedOn)).ShouldBe(
        [
            ("cord", (int?)null, (string?)null, (DateOnly?)null),
            ("corb", 450, null, null),
            ("cora", 599, "$598.50 per employee/month", new DateOnly(2026, 10, 30)),
            ("corc", 300, null, null),
        ]);
    }

    [Fact]
    public async Task Get_EmployerOfRecord_PriceAgreesWithListingProviderPageAndLlmsTxt()
    {
        var client = _factory.CreateClient();
        var ct = TestContext.Current.CancellationToken;

        var servicePrice = (await EorRowsAsync())["/providers/corb"].Price;
        var listing = WebUtility.HtmlDecode(await GetOkAsync("/"));
        var providerPage = WebUtility.HtmlDecode(await GetOkAsync("/providers/corb"));
        var llms = await client.GetStringAsync(new Uri("/llms.txt", UriKind.Relative), ct);

        servicePrice.ShouldBe("$450");
        ListingPrice().Match(Table(listing)).Groups[1].Value.ShouldBe(servicePrice);
        ProviderPagePrice().Match(providerPage).Groups[1].Value.ShouldBe(servicePrice);
        llms.ShouldContain($"- [Corb]({Base}/providers/corb): EOR from {servicePrice}/employee/month");
    }

    // ---- other services: price rows, not the base price ----

    [Fact]
    public async Task Get_Peo_UsesPeoRowsNotBasePrice()
    {
        var html = await GetOkAsync("/services/peo");

        RowLinks(html).ShouldBe(["/providers/corb", "/providers/cora"]);
        PriceCells().Matches(Table(html)).Select(m => m.Groups[1].Value.Trim()).ShouldBe(["Not published", "$120"]);
    }

    [Fact]
    public async Task Get_ContractorOfRecord_UsesCorRowsNotBasePrice() =>
        (await RowsAsync("/services/contractor-of-record"))["/providers/corb"].ShouldBe(("$231", "€200 per contractor/month"));

    [Fact]
    public async Task Get_GlobalPayrollWithoutPrices_SaysNotPublished()
    {
        var html = await GetOkAsync("/services/global-payroll");

        Lead().Match(html).Groups[1].Value.ShouldStartWith("3 providers list global payroll; their prices are not published.");
        PriceCells().Matches(Table(html)).Select(m => m.Groups[1].Value.Trim()).ShouldAllBe(p => p == "Not published");
    }

    [Fact]
    public async Task Get_ServicePage_DataCheckedIsLatestProviderUpdate() =>
        (await GetOkAsync("/services/contractor-of-record")).ShouldContain("Data checked <time datetime=\"2026-11-20\">20 Nov 2026</time>.");

    // ---- thin-page guard ----

    [Theory]
    [InlineData("employer-of-record")]
    [InlineData("contractor-of-record")]
    [InlineData("global-payroll")]
    public async Task Get_ServiceWithThreeOrMoreProviders_IsIndexable(string slug) =>
        Html.Robots(await GetOkAsync($"/services/{slug}")).ShouldBe("index, follow, max-snippet:-1, max-image-preview:large");

    [Fact]
    public async Task Get_ServiceWithTwoProviders_IsNoindex() =>
        Html.Robots(await GetOkAsync("/services/peo")).ShouldBe("noindex, follow");

    [Fact]
    public async Task Get_ServiceWithNoProviders_SaysNoneListedAndIsNoindex()
    {
        await using var empty = new ApiFactory();
        var response = await empty.CreateClient().GetAsync(new Uri("/services/peo", UriKind.Relative), TestContext.Current.CancellationToken);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, html);
        Html.Robots(html).ShouldBe("noindex, follow");
        Lead().Match(html).Groups[1].Value.ShouldBe("No provider in our directory lists PEO (professional employer organization) yet.");
        html.ShouldNotContain("<table");
        html.ShouldNotContain("Data checked <time");
    }

    // ---- FAQ ----

    [Fact]
    public async Task Get_EmployerOfRecord_FaqHasEntityModelQuestion() =>
        Section(await GetOkAsync("/services/employer-of-record"), "faq").ShouldContain("<h3>Do employer of record providers own their local entities?</h3>");

    [Theory]
    [InlineData("contractor-of-record")]
    [InlineData("global-payroll")]
    [InlineData("peo")]
    public async Task Get_OtherServicePage_FaqHasNoEntityModelQuestion(string slug) =>
        Section(await GetOkAsync($"/services/{slug}"), "faq").ShouldNotContain("own their local entities");

    // ---- other URLs ----

    [Theory]
    [InlineData("/services/hris")]
    [InlineData("/services/visa-immigration")]
    [InlineData("/services/no-such-service")]
    [InlineData("/services/employer_of_record")]
    public async Task Get_ServiceWithoutPage_Returns404FriendlyHtml(string url)
    {
        var response = await _factory.CreateClient().GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        html.ShouldContain("Page not found</h1>");
        Html.Robots(html).ShouldBe("noindex, follow");
    }

    [Fact]
    public async Task Get_UpperCaseSlug_ServesPageWithLowerCaseCanonical() =>
        Html.Canonical(await GetOkAsync("/services/Employer-Of-Record")).ShouldBe($"{Base}/services/employer-of-record");

    [Fact]
    public async Task Get_LegacyEorSlug_Redirects301ToEmployerOfRecord()
    {
        var client = _factory.CreateClient(new() { AllowAutoRedirect = false });

        var response = await client.GetAsync(new Uri("/services/eor", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.MovedPermanently);
        response.Headers.Location.ShouldBe(new Uri("/services/employer-of-record", UriKind.Relative));
    }

    [Fact]
    public async Task GetListing_LegacyEorServiceFilter_StillFilters()
    {
        var table = Table(await GetOkAsync("/?service=eor"));

        table.ShouldContain("/providers/cord");
        table.ShouldNotContain("/providers/hris-only");
    }

    [Fact]
    public async Task GetApi_LegacyEorServiceFilter_ReturnsNewSlug()
    {
        var json = await _factory.CreateClient().GetStringAsync(new Uri("/api/providers?service=eor", UriKind.Relative), TestContext.Current.CancellationToken);

        json.ShouldContain("\"employer-of-record\"", Case.Sensitive);
        json.ShouldNotContain("\"eor\"", Case.Sensitive);
        json.ShouldNotContain("hris-only");
    }

    // ---- layout ----

    [Theory]
    [InlineData("/")]
    [InlineData("/about")]
    [InlineData("/developers")]
    [InlineData("/providers/cora")]
    [InlineData("/services/peo")]
    public async Task Layout_Header_ServicesMenuListsEveryServicePage(string path)
    {
        var header = Header(await GetOkAsync(path));

        header.ShouldContain("<details class=\"site-nav-menu\">", Case.Sensitive);
        header.ShouldContain("<summary class=\"site-nav-link\">Services</summary>", Case.Sensitive);
        foreach (var page in ServicePages.All)
        {
            header.ShouldContain($"href=\"{page.Path}\"", Case.Sensitive);
            header.ShouldContain($">{page.NavName}</a>", Case.Sensitive);
        }
    }

    [Fact]
    public async Task Layout_Header_NotFoundPageHasServicesMenu()
    {
        var response = await _factory.CreateClient().GetAsync(new Uri("/no-such-page", UriKind.Relative), TestContext.Current.CancellationToken);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        Header(html).ShouldContain("<summary class=\"site-nav-link\">Services</summary>", Case.Sensitive);
    }

    [Fact]
    public async Task Layout_Header_MarksCurrentServicePage()
    {
        var header = Header(await GetOkAsync("/services/contractor-of-record"));

        header.ShouldContain("<a href=\"/services/contractor-of-record\" aria-current=\"page\">", Case.Sensitive);
        header.ShouldNotContain("<a href=\"/services/peo\" aria-current", Case.Sensitive);
    }

    [Fact]
    public async Task Layout_Footer_LinksEveryServicePage()
    {
        var footer = Footer(await GetOkAsync("/about"));

        foreach (var page in ServicePages.All)
        {
            footer.ShouldContain($"<a href=\"{page.Path}\">{page.NavName} providers</a>", Case.Sensitive);
        }
    }

    // ---- sitemap and llms.txt ----

    [Fact]
    public async Task Sitemap_Get_ListsIndexableServicePagesOnly()
    {
        var locs = (await SitemapAsync()).Keys.Where(l => l.Contains("/services/", StringComparison.Ordinal));

        locs.ShouldBe([$"{Base}/services/employer-of-record", $"{Base}/services/contractor-of-record", $"{Base}/services/global-payroll"]);
    }

    [Fact]
    public async Task Sitemap_Get_ServiceLastmodIsLatestUpdateOfItsListedProviders()
    {
        var sitemap = await SitemapAsync();

        sitemap[$"{Base}/services/contractor-of-record"].ShouldBe("2026-11-20"); // Hidden COR (2026-12-01) has no page
        sitemap[$"{Base}/services/global-payroll"].ShouldBe("2026-11-20");
    }

    [Fact]
    public async Task LlmsTxt_Get_ListsIndexableServicesWithCountAndLowestPrice()
    {
        var text = await _factory.CreateClient().GetStringAsync(new Uri("/llms.txt", UriKind.Relative), TestContext.Current.CancellationToken);

        text.ShouldContain($"- [Contractor of record providers]({Base}/services/contractor-of-record): 4 providers, published prices from $100/contractor/month\n");
        text.ShouldContain($"- [Employer of Record providers]({Base}/services/employer-of-record): 4 providers, published prices from $300/employee/month\n");
        text.ShouldContain($"- [Global payroll providers]({Base}/services/global-payroll): 3 providers, prices not published\n");
        text.ShouldNotContain("/services/peo");
    }

    // ---- helpers ----

    private static List<ProviderService> Services(params string[] slugs) =>
        slugs.Select(s => new ProviderService { ServiceId = ServiceSeed.Id(s) }).ToList();

    private static DateTimeOffset Date(int year, int month, int day) => new(year, month, day, 10, 0, 0, TimeSpan.Zero);

    private static ProviderPrice Price(
        ServiceKind service, long amount, string currency, long? usd, string? country = null, PriceStatus status = PriceStatus.Published,
        PricePeriod period = PricePeriod.PerContractorMonth, string? plan = null, string? asStated = null, DateOnly? verifiedOn = null) =>
        new()
        {
            Service = service,
            Status = status,
            AmountMinor = amount,
            Currency = currency,
            AmountUsdMinor = usd,
            Period = period,
            CountryCode = country,
            Plan = plan,
            AsStated = asStated,
            VerifiedOn = verifiedOn,
        };

    private async Task<string> GetOkAsync(string url)
    {
        var response = await _factory.CreateClient().GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, html);
        return html;
    }

    private async Task<Dictionary<string, string?>> SitemapAsync() =>
        XDocument.Parse(await _factory.CreateClient().GetStringAsync(new Uri("/sitemap.xml", UriKind.Relative), TestContext.Current.CancellationToken))
            .Descendants(Ns + "url")
            .ToDictionary(u => u.Element(Ns + "loc")!.Value, u => u.Element(Ns + "lastmod")?.Value);

    private Task<Dictionary<string, (string Price, string AsStated)>> EorRowsAsync() => RowsAsync("/services/employer-of-record");

    /// <summary>Provider link → (price cell, as-stated cell as text without tags and with collapsed whitespace), HTML-decoded.</summary>
    private async Task<Dictionary<string, (string Price, string AsStated)>> RowsAsync(string url) =>
        PriceRows().Matches(Table(await GetOkAsync(url)))
            .ToDictionary(
                m => m.Groups[1].Value,
                m => (WebUtility.HtmlDecode(m.Groups[2].Value).Trim(), CellText(m.Groups[3].Value)));

    private static string CellText(string cell) =>
        Whitespace().Replace(WebUtility.HtmlDecode(Tag().Replace(cell, string.Empty)), " ").Trim();

    private static List<string> RowLinks(string html) =>
        RowLink().Matches(Table(html)).Select(m => m.Groups[1].Value).ToList();

    private static string Table(string html) => Slice(html, "<tbody", "</tbody>");

    private static string Header(string html) => Slice(html, "<header", "</header>");

    private static string Footer(string html) => Slice(html, "<footer", "</footer>");

    private static string Section(string html, string id) => Slice(html, $"id=\"{id}\"", "</section>");

    private static string Slice(string html, string from, string to)
    {
        var start = html.IndexOf(from, StringComparison.Ordinal);
        start.ShouldBeGreaterThanOrEqualTo(0, $"no {from}");
        return html[start..html.IndexOf(to, start, StringComparison.Ordinal)];
    }

    [GeneratedRegex("<title>([^<]*)</title>")]
    private static partial Regex Title();

    [GeneratedRegex("<p class=\"lead page-lead\">([^<]*)</p>")]
    private static partial Regex Lead();

    [GeneratedRegex("<th scope=\"row\"[^>]*>\\s*<a href=\"([^\"]+)\"")]
    private static partial Regex RowLink();

    [GeneratedRegex("</th>\\s*<td class=\"num\" data-label=\"[^\"]*\"[^>]*>([^<]*)</td>")]
    private static partial Regex PriceCells();

    [GeneratedRegex("<th scope=\"row\"[^>]*>\\s*<a href=\"([^\"]+)\">[^<]*</a>\\s*</th>\\s*<td class=\"num\" data-label=\"[^\"]*\"[^>]*>([^<]*)</td>\\s*<td class=\"wide-cell\" data-label=\"As stated\"[^>]*>((?:(?!</td>).)*)</td>", RegexOptions.Singleline)]
    private static partial Regex PriceRows();

    [GeneratedRegex("<a href=\"/providers/corb\">Corb</a>\\s*</th>\\s*<td class=\"num[^\"]*\"[^>]*>([^<]*)</td>")]
    private static partial Regex ListingPrice();

    [GeneratedRegex("EOR starts at ([^ <]*) per employee per month")]
    private static partial Regex ProviderPagePrice();

    [GeneratedRegex("<h3>([^<]*)</h3>\\s*<p>([^<]*)</p>")]
    private static partial Regex FaqEntries();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tag();

    [GeneratedRegex("\\s+")]
    private static partial Regex Whitespace();
}
