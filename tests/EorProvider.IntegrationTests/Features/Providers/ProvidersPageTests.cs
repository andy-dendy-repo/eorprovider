using System.Net;
using System.Text.RegularExpressions;
using EorProvider.Api.Domain;
using EorProvider.Api.Features.Providers.ListProviders;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.IntegrationTests.Features.Providers;

/// <summary>The listing page at <c>/</c>. Seed: <see cref="SiteSeed"/>, written before the first request (pages are output-cached).</summary>
public sealed partial class ProvidersPageTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new();

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    private static readonly string[] ColumnLabels =
        ["Provider", "From (USD/employee/month)", "Countries", "Services", "Founded", "HQ"];

    [Fact]
    public async Task Get_EmptyDatabase_Returns200WithNoTable()
    {
        await using var empty = new ApiFactory();

        var response = await empty.CreateClient().GetAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        html.ShouldContain("No EOR providers are listed yet.");
        html.ShouldNotContain("<table");
    }

    [Fact]
    public async Task Get_Seeded_ReturnsHtmlWithOneH1()
    {
        var response = await _factory.CreateClient().GetAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("text/html");
        Html.H1Count(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBe(1);
    }

    [Fact]
    public async Task Get_Seeded_LinksRowsToProviderPages()
    {
        var html = await GetHtmlAsync("/");

        html.ShouldContain("<a href=\"/providers/alpha-eor\">Alpha EOR</a>");
        html.ShouldContain("<a href=\"/providers/beta-eor\">Beta EOR</a>");
        html.ShouldContain("Legacy EOR");
    }

    [Fact]
    public async Task Get_Seeded_LeadStatesCountAndMedian() =>
        (await GetHtmlAsync("/")).ShouldContain("4 EOR providers compared on published price, country coverage and entity model. " +
            "Median published price $599 per employee per month (from 3 providers that publish a price).");

    [Fact]
    public async Task Get_NoQuery_IsIndexableWithRootCanonical()
    {
        var html = await GetHtmlAsync("/");

        Html.Robots(html).ShouldBe(PageMeta.IndexRobots);
        Html.Canonical(html).ShouldBe("https://eorprovider.com/");
    }

    [Theory]
    [InlineData("/?q=alpha")]
    [InlineData("/?sort=-price")]
    [InlineData("/?page=1")]
    public async Task Get_AnyQueryString_IsNoIndexWithRootCanonical(string url)
    {
        var html = await GetHtmlAsync(url);

        Html.Robots(html).ShouldBe("noindex, follow");
        Html.Canonical(html).ShouldBe("https://eorprovider.com/");
    }

    [Fact]
    public async Task Get_Filter_ShowsOnlyMatchingRows()
    {
        var html = await GetHtmlAsync("/?q=beta");
        var table = html[html.IndexOf("<table", StringComparison.Ordinal)..html.IndexOf("</table>", StringComparison.Ordinal)];

        table.ShouldContain("/providers/beta-eor");
        table.ShouldNotContain("/providers/alpha-eor"); // the FAQ below the table still links the coverage leaders
    }

    [Fact]
    public async Task Get_Seeded_JsonLdHasWebsiteOrganizationItemListAndFaq()
    {
        using var jsonLd = Html.JsonLd(await GetHtmlAsync("/"));

        jsonLd.RootElement.GetProperty("@context").GetString().ShouldBe("https://schema.org");
        Html.Nodes(jsonLd, "WebSite").ShouldHaveSingleItem();
        Html.Nodes(jsonLd, "Organization").ShouldHaveSingleItem().GetProperty("email").GetString().ShouldBe(SiteSettings.ContactEmail);
        Html.Nodes(jsonLd, "FAQPage").ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Get_Seeded_ItemListLinksProvidersWithSlugs()
    {
        using var jsonLd = Html.JsonLd(await GetHtmlAsync("/"));

        var list = Html.Nodes(jsonLd, "ItemList").ShouldHaveSingleItem();
        list.GetProperty("numberOfItems").GetInt32().ShouldBe(4);
        var alpha = list.GetProperty("itemListElement").EnumerateArray().Single(i => i.GetProperty("name").GetString() == "Alpha EOR");
        alpha.GetProperty("position").GetInt32().ShouldBe(1);
        alpha.GetProperty("url").GetString().ShouldBe("https://eorprovider.com/providers/alpha-eor");
        var legacy = list.GetProperty("itemListElement").EnumerateArray().Single(i => i.GetProperty("name").GetString() == "Legacy EOR");
        legacy.TryGetProperty("url", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task Get_Seeded_FaqJsonLdRepeatsVisibleAnswers()
    {
        var html = await GetHtmlAsync("/");
        using var jsonLd = Html.JsonLd(html);

        var questions = Html.Nodes(jsonLd, "FAQPage").Single().GetProperty("mainEntity").EnumerateArray()
            .Select(q => q.GetProperty("name").GetString())
            .ToList();
        questions.ShouldBe([
            "How much does an Employer of Record cost?",
            "Which EOR providers cover the most countries?",
            "What is an Employer of Record?",
        ]);
        html.ShouldContain("<a href=\"/providers/beta-eor\">Beta EOR</a> (150 countries)");
    }

    [Fact]
    public async Task Get_InvalidFilter_Returns400WithErrorAndNoTable()
    {
        var response = await _factory.CreateClient().GetAsync(new Uri("/?minPrice=abc", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("text/html");
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        html.ShouldContain("<code>minPrice</code>");
        html.ShouldContain("Fix the filters above to see providers.");
        html.ShouldNotContain("<table");
    }

    [Fact]
    public async Task Get_InvalidFilter_RendersListingNotTheErrorPage()
    {
        var html = await (await _factory.CreateClient().GetAsync(new Uri("/?country=USA", UriKind.Relative), TestContext.Current.CancellationToken))
            .Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Html.H1Count(html).ShouldBe(1);
        html.ShouldContain("Employer of Record (EOR) providers compared</h1>");
        html.ShouldContain("id=\"e-country\"");
    }

    [Fact]
    public async Task Get_InvalidFilter_JsonLdHasNoItemList()
    {
        var response = await _factory.CreateClient().GetAsync(new Uri("/?sort=bogus", UriKind.Relative), TestContext.Current.CancellationToken);
        using var jsonLd = Html.JsonLd(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        Html.Nodes(jsonLd, "ItemList").ShouldBeEmpty();
    }

    [Fact]
    public async Task Get_ProvidersIndex_Redirects301ToRoot()
    {
        var client = _factory.CreateClient(new() { AllowAutoRedirect = false });

        var response = await client.GetAsync(new Uri("/providers", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.MovedPermanently);
        response.Headers.Location.ShouldBe(new Uri("/", UriKind.Relative));
    }

    // ---- hero search (outside the filter form, submits it through form="filters") ----

    [Fact]
    public async Task Get_Seeded_SearchInputSubmitsFilterFormFromOutsideIt()
    {
        var html = await GetHtmlAsync("/");

        var input = SearchInput().Match(html);
        input.Success.ShouldBeTrue("page has no #f-q input");
        input.Value.ShouldContain("form=\"filters\"", Case.Sensitive);
        input.Value.ShouldContain("name=\"q\"", Case.Sensitive);
        Html.Slice(html, "<form id=\"filters\"", "</form>").ShouldNotContain("id=\"f-q\"");
    }

    [Fact]
    public async Task Get_Seeded_HeroSearchButtonSubmitsFilterForm()
    {
        var hero = Html.Slice(await GetHtmlAsync("/"), "<section class=\"hero\"", "</section>");

        var button = SubmitButton().Match(hero);
        button.Success.ShouldBeTrue("hero has no submit button");
        button.Value.ShouldContain("form=\"filters\"", Case.Sensitive);
    }

    [Fact]
    public async Task Get_Seeded_FiltersApplyOnChangeWithNoScriptApplyFallback()
    {
        var html = await GetHtmlAsync("/");
        var form = Html.Slice(html, "<form id=\"filters\"", "</form>");

        // The only Apply button is the no-JS fallback; filters.js submits on change.
        SubmitButton().Count(form).ShouldBe(1);
        form.ShouldContain("<noscript><button class=\"btn btn-primary\" type=\"submit\">Apply</button></noscript>", Case.Sensitive);
        html.ShouldContain("/js/filters.js", Case.Sensitive);
    }

    [Fact]
    public async Task Get_DefaultSort_HasNoHiddenSortInput() =>
        Html.Slice(await GetHtmlAsync("/"), "<form id=\"filters\"", "</form>").ShouldNotContain("name=\"sort\"", Case.Sensitive);

    [Fact]
    public async Task Get_ExplicitDefaultSort_HasNoHiddenSortInput() =>
        Html.Slice(await GetHtmlAsync("/?sort=-completeness"), "<form id=\"filters\"", "</form>").ShouldNotContain("name=\"sort\"", Case.Sensitive);

    [Fact]
    public async Task Get_AscendingCompleteness_KeepsSortInHiddenInput() =>
        Html.Slice(await GetHtmlAsync("/?sort=completeness"), "<form id=\"filters\"", "</form>")
            .ShouldContain("<input type=\"hidden\" name=\"sort\" value=\"completeness\">", Case.Sensitive);

    [Fact]
    public async Task Get_Sorted_KeepsSortWhenFiltersChange() =>
        Html.Slice(await GetHtmlAsync("/?sort=-price"), "<form id=\"filters\"", "</form>")
            .ShouldContain("<input type=\"hidden\" name=\"sort\" value=\"-price\">", Case.Sensitive);

    [Fact]
    public async Task Get_Query_KeepsSearchTextInHeroInput() =>
        SearchInput().Match(await GetHtmlAsync("/?q=beta")).Value.ShouldContain("value=\"beta\"", Case.Sensitive);

    // ---- hero quick links and stats card ----

    [Fact]
    public async Task Get_Seeded_QuickLinksPointToEveryServicePage()
    {
        var quickLinks = Html.Slice(await GetHtmlAsync("/"), "<nav class=\"quick-links\" aria-label=\"Browse by service\">", "</nav>");

        Hrefs().Matches(quickLinks).Select(m => m.Groups[1].Value).ShouldBe(ServicePages.All.Select(s => s.Path));
    }

    [Fact]
    public async Task Get_Seeded_StatsCardShowsProviderCountryAndPricedCounts()
    {
        var stats = StatsCard(await GetHtmlAsync("/"));

        Stat(stats, "providers listed").ShouldBe("4");
        Stat(stats, "countries with listed providers").ShouldBe("1"); // only Alpha has country rows (US)
        Html.Text(stats).ShouldContain("3 providers publish a price.", Case.Sensitive);
    }

    [Fact]
    public async Task Get_Seeded_StatsCardShowsMedianAndRange()
    {
        var stats = StatsCard(await GetHtmlAsync("/"));

        Stat(stats, "median published price").ShouldBe("$599 /employee/month"); // "/employee/month" is a <small> after the amount
        Stat(stats, "price range").ShouldBe("$399 to $999");
    }

    [Fact]
    public async Task Get_Seeded_HeroShowsDataUpdatedTime()
    {
        var hero = Html.Slice(await GetHtmlAsync("/"), "<section class=\"hero\"", "</section>");

        hero.ShouldContain("Data updated <time datetime=\"2026-11-20\">20 Nov 2026</time>", Case.Sensitive);
    }

    [Fact]
    public async Task Get_NoPublishedPrices_MedianNotPublishedAndNoRange()
    {
        await using var unpriced = new ApiFactory();
        _ = unpriced.Server;
        await unpriced.SeedAsync(db => db.Providers.Add(new Provider
        {
            Name = "Unpriced EOR",
            Slug = "unpriced-eor",
            CountriesCovered = 40,
            Services = [new() { ServiceId = ServiceSeed.Id("employer-of-record") }],
            UpdatedAt = SiteSeed.AlphaUpdated,
        }));

        var stats = StatsCard(await GetHtmlAsync(unpriced, "/"));

        Stat(stats, "providers listed").ShouldBe("1");
        Stat(stats, "median published price").ShouldBe("Not published");
        stats.ShouldNotContain("price range");
        Html.Text(stats).ShouldContain("0 providers publish a price.", Case.Sensitive);
    }

    [Fact]
    public async Task Get_EmptyDatabase_StatsShowZeroAndNoDataUpdated()
    {
        await using var empty = new ApiFactory();

        var html = await GetHtmlAsync(empty, "/");

        Stat(StatsCard(html), "providers listed").ShouldBe("0");
        StatsCard(html).ShouldNotContain("price range");
        Html.Slice(html, "<section class=\"hero\"", "</section>").ShouldNotContain("<time");
    }

    // ---- table, method section, layout ----

    [Fact]
    public async Task Get_Seeded_EveryCellHasItsColumnLabel()
    {
        var tbody = Html.Slice(await GetHtmlAsync("/"), "<tbody", "</tbody>");

        var rows = Rows().Matches(tbody).Select(m => m.Value).ToList();
        rows.Count.ShouldBe(4);
        rows.ShouldAllBe(row => Html.CellLabels(row).SequenceEqual(ColumnLabels));
    }

    [Fact]
    public async Task Get_Seeded_PriceCellsShowPriceOrNotPublished()
    {
        var html = await GetHtmlAsync("/");

        Html.CellTexts(html, "Provider").ShouldBe(["A Alpha EOR", "B Beta EOR", "L Legacy EOR", "T Thin Co"]);
        Html.CellTexts(html, "From (USD/employee/month)").ShouldBe(["$399", "$599", "$999", "Not published"]);
    }

    [Fact]
    public async Task Get_Seeded_RowsHaveMonograms()
    {
        var html = await GetHtmlAsync("/");

        html.ShouldContain($"<span class=\"monogram {ProvidersPageModel.MonogramClass("Alpha EOR")}\" aria-hidden=\"true\">A</span>", Case.Sensitive);
    }

    [Fact]
    public async Task Get_SortedByPrice_MobileSortMarksOnlyPriceCurrent()
    {
        var sortNav = Html.Slice(await GetHtmlAsync("/?sort=-price"), "<nav class=\"sort-nav", "</nav>");

        CurrentSortLinks().Matches(sortNav).Select(m => m.Groups[1].Value).ShouldBe(["Price "]); // text, then the direction arrow span
        sortNav.ShouldContain("<span class=\"visually-hidden\">(descending)</span>");
    }

    [Fact]
    public async Task Get_Seeded_HasNoDirectoryListingColumnOrText()
    {
        var html = await GetHtmlAsync("/");

        html.ShouldNotContain("Listed on", Case.Insensitive);
        html.ShouldNotContain("sort=sources", Case.Insensitive);
        Html.Slice(html, "<table", "</table>").ShouldNotContain("director", Case.Insensitive); // the method text still names directories as a data source
    }

    [Fact]
    public async Task Get_Seeded_MostCompleteIsFirstMobileSortLink()
    {
        var sortNav = Html.Slice(await GetHtmlAsync("/"), "<nav class=\"sort-nav", "</nav>");

        SortLinkTexts().Matches(sortNav).Select(m => m.Groups[1].Value.Trim())
            .ShouldBe(["Most complete", "Name", "Price", "Countries", "Founded"]);
    }

    [Fact]
    public async Task Get_DefaultSort_MostCompleteLinkTogglesToAscending()
    {
        // Default is -completeness, so "Most complete" is the active link and toggles direction like every other sort link.
        var sortNav = Html.Slice(await GetHtmlAsync("/"), "<nav class=\"sort-nav", "</nav>");

        MostCompleteHref(sortNav).ShouldBe("/?sort=completeness");
    }

    [Theory]
    [InlineData("/?sort=price")]
    [InlineData("/?sort=-price")]
    [InlineData("/?sort=completeness")]
    public async Task Get_AnySortButDefault_MostCompleteLinkReturnsToRoot(string url)
    {
        var sortNav = Html.Slice(await GetHtmlAsync(url), "<nav class=\"sort-nav", "</nav>");

        MostCompleteHref(sortNav).ShouldBe("/");
    }

    [Fact]
    public async Task Get_DefaultSort_MobileSortMarksMostCompleteCurrent()
    {
        var sortNav = Html.Slice(await GetHtmlAsync("/"), "<nav class=\"sort-nav", "</nav>");

        CurrentSortLinks().Matches(sortNav).Select(m => m.Groups[1].Value).ShouldBe(["Most complete "]);
    }

    [Fact]
    public async Task Get_DefaultSort_NoColumnHeaderHasAriaSort() =>
        Html.Slice(await GetHtmlAsync("/"), "<thead", "</thead>").ShouldNotContain("aria-sort=", Case.Sensitive);

    [Fact]
    public async Task Get_SortedByPrice_OnlyPriceHeaderHasAriaSort() =>
        Regex.Count(Html.Slice(await GetHtmlAsync("/?sort=price"), "<thead", "</thead>"), "aria-sort=").ShouldBe(1);

    [Fact]
    public async Task Get_DefaultSort_NameHeaderLinkStartsAscending() =>
        Html.Slice(await GetHtmlAsync("/"), "<thead", "</thead>").ShouldContain("<a href=\"/?sort=name\">Provider</a>", Case.Sensitive);

    [Fact]
    public async Task Get_Seeded_HasMethodSectionLabelledByItsHeading()
    {
        var html = await GetHtmlAsync("/");

        html.ShouldContain("<section class=\"method\" aria-labelledby=\"method-title\">", Case.Sensitive);
        html.ShouldContain("<h2 id=\"method-title\">", Case.Sensitive);
    }

    [Fact]
    public async Task Get_Seeded_FaqKeepsTitleAndQuestionHeadings()
    {
        var faq = Html.Slice(await GetHtmlAsync("/"), "<section class=\"faq\" aria-labelledby=\"faq-title\">", "</section>");

        faq.ShouldContain("<h2 id=\"faq-title\">", Case.Sensitive);
        Regex.Count(faq, "<h3>").ShouldBe(3);
    }

    [Fact]
    public async Task Get_Seeded_MainIsFullBleed() =>
        (await GetHtmlAsync("/")).ShouldContain("<main id=\"main\" class=\"site-main\" tabindex=\"-1\">", Case.Sensitive);

    private Task<string> GetHtmlAsync(string url) => GetHtmlAsync(_factory, url);

    private static async Task<string> GetHtmlAsync(ApiFactory factory, string url)
    {
        var response = await factory.CreateClient().GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, html);
        return html;
    }

    private static string StatsCard(string html) => Html.Slice(html, "<aside class=\"stats-card\"", "</aside>");

    /// <summary>Text of the <c>dd</c> after the <c>dt</c> with this label in the stats card.</summary>
    private static string Stat(string stats, string label)
    {
        var match = Regex.Match(stats, $"<dt>{Regex.Escape(label)}</dt>\\s*<dd>(.*?)</dd>", RegexOptions.Singleline);
        match.Success.ShouldBeTrue($"stats card has no '{label}'");
        return Html.Text(match.Groups[1].Value);
    }

    [GeneratedRegex("<input[^>]*id=\"f-q\"[^>]*>")]
    private static partial Regex SearchInput();

    [GeneratedRegex("<button[^>]*type=\"submit\"[^>]*>")]
    private static partial Regex SubmitButton();

    [GeneratedRegex("<a href=\"([^\"]*)\"")]
    private static partial Regex Hrefs();

    [GeneratedRegex("<tr[ >].*?</tr>", RegexOptions.Singleline)]
    private static partial Regex Rows();

    [GeneratedRegex("<a href=\"[^\"]*\" aria-current=\"true\">([^<]*)<")]
    private static partial Regex CurrentSortLinks();

    [GeneratedRegex("<a href=\"[^\"]*\"[^>]*>([^<]*)<")]
    private static partial Regex SortLinkTexts();

    [GeneratedRegex("<a href=\"([^\"]*)\"[^>]*>Most complete[ <]")]
    private static partial Regex MostCompleteLink();

    private static string MostCompleteHref(string sortNav)
    {
        var match = MostCompleteLink().Match(sortNav);
        match.Success.ShouldBeTrue("sort nav has no 'Most complete' link");
        return System.Net.WebUtility.HtmlDecode(match.Groups[1].Value);
    }
}
