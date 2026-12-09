using System.Net;
using System.Xml.Linq;

namespace EorProvider.IntegrationTests.Features.Seo;

/// <summary>/robots.txt, /sitemap.xml and /llms.txt. Seed: <see cref="SiteSeed"/>.</summary>
public sealed class SeoFilesTests : IAsyncLifetime
{
    private static readonly XNamespace Ns = "http://www.sitemaps.org/schemas/sitemap/0.9";

    private readonly ApiFactory _factory = new();

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    // ---- robots.txt ----

    [Fact]
    public async Task Robots_Get_ReturnsUtf8PlainText()
    {
        var response = await GetAsync("/robots.txt");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("text/plain");
        response.Content.Headers.ContentType?.CharSet.ShouldBe("utf-8");
    }

    [Fact]
    public async Task Robots_Get_PointsToSitemapOnConfiguredBaseUrl() =>
        (await ReadAsync("/robots.txt")).ShouldContain("Sitemap: https://eorprovider.com/sitemap.xml");

    // ---- sitemap.xml ----

    [Fact]
    public async Task Sitemap_Get_ReturnsApplicationXml()
    {
        var response = await GetAsync("/sitemap.xml");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/xml");
    }

    [Fact]
    public async Task Sitemap_Get_ListsRootAboutDevelopersAndIndexableProvidersOnly() =>
        (await LocsAsync()).Keys.ShouldBe(
        [
            "https://eorprovider.com/",
            "https://eorprovider.com/about",
            "https://eorprovider.com/developers",
            "https://eorprovider.com/providers/alpha-eor",
            "https://eorprovider.com/providers/beta-eor",
        ]);

    [Fact]
    public async Task Sitemap_Get_ProviderLastmodIsItsUpdateDate() =>
        (await LocsAsync())["https://eorprovider.com/providers/alpha-eor"].ShouldBe("2026-11-01");

    [Fact]
    public async Task Sitemap_Get_RootLastmodIsLatestUpdate() =>
        (await LocsAsync())["https://eorprovider.com/"].ShouldBe("2026-11-20");

    [Fact]
    public async Task Sitemap_EmptyDatabase_HasRootWithoutLastmod()
    {
        await using var empty = new ApiFactory();
        var xml = await (await empty.CreateClient().GetAsync(new Uri("/sitemap.xml", UriKind.Relative), TestContext.Current.CancellationToken))
            .Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        var urls = XDocument.Parse(xml).Descendants(Ns + "url").ToList();

        urls.Select(u => u.Element(Ns + "loc")!.Value).ShouldBe(["https://eorprovider.com/", "https://eorprovider.com/about", "https://eorprovider.com/developers"]);
        urls.ShouldAllBe(u => u.Element(Ns + "lastmod") == null);
    }

    // ---- llms.txt ----

    [Fact]
    public async Task LlmsTxt_Get_ReturnsUtf8PlainText()
    {
        var response = await GetAsync("/llms.txt");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("text/plain");
        response.Content.Headers.ContentType?.CharSet.ShouldBe("utf-8");
    }

    [Fact]
    public async Task LlmsTxt_Get_SummaryUsesSiteStats() =>
        (await ReadAsync("/llms.txt")).ShouldContain(
            "> Neutral comparison of 4 Employer of Record (EOR) providers on published price, country coverage and entity model. " +
            "Median published EOR price: $599 per employee per month. Data checked 2026-11-20.");

    [Fact]
    public async Task LlmsTxt_Get_ListsIndexableProvidersOnly()
    {
        var text = await ReadAsync("/llms.txt");

        text.ShouldContain("- [Alpha EOR](https://eorprovider.com/providers/alpha-eor): EOR from $399/employee/month, 100 countries, entity model: Owned entities");
        text.ShouldContain("- [Beta EOR](https://eorprovider.com/providers/beta-eor)");
        text.ShouldNotContain("Thin Co");
        text.ShouldNotContain("Legacy EOR");
    }

    // ---- helpers ----

    private Task<HttpResponseMessage> GetAsync(string url) =>
        _factory.CreateClient().GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);

    private async Task<string> ReadAsync(string url) =>
        await (await GetAsync(url)).Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

    /// <summary>Sitemap loc → lastmod (null when absent), in document order.</summary>
    private async Task<Dictionary<string, string?>> LocsAsync() =>
        XDocument.Parse(await ReadAsync("/sitemap.xml"))
            .Descendants(Ns + "url")
            .ToDictionary(u => u.Element(Ns + "loc")!.Value, u => u.Element(Ns + "lastmod")?.Value);
}
