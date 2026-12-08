using System.Net;
using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.IntegrationTests.Features.Providers;

/// <summary>The listing page at <c>/</c>. Seed: <see cref="SiteSeed"/>, written before the first request (pages are output-cached).</summary>
public sealed class ProvidersPageTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new();

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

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

    private async Task<string> GetHtmlAsync(string url)
    {
        var response = await _factory.CreateClient().GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, html);
        return html;
    }
}
