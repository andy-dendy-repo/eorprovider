using System.Net;
using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.IntegrationTests.Features.Site;

/// <summary>/about and the friendly not-found page (status code pages re-execute to /not-found outside /api).</summary>
public sealed class SitePagesTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new();

    public ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    // ---- about ----

    [Fact]
    public async Task About_Get_Returns200WithOneH1AndCanonical()
    {
        var response = await GetAsync("/about");
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        Html.H1Count(html).ShouldBe(1);
        Html.Canonical(html).ShouldBe("https://eorprovider.com/about");
    }

    [Fact]
    public async Task About_Get_SaysEditorsSetTheOrderNotDirectoryListings()
    {
        var html = await ReadAsync("/about");

        html.ShouldContain("Providers are listed in an order set by the EOR Provider editors.", Case.Sensitive);
        html.ShouldNotContain("directory listings", Case.Insensitive);
    }

    [Fact]
    public async Task About_Get_OffersNoSortingOrCompletenessOrder()
    {
        var html = await ReadAsync("/about");

        html.ShouldNotContain("how complete", Case.Insensitive);
        html.ShouldNotContain("a field you choose", Case.Insensitive);
    }

    [Fact]
    public async Task About_Get_ShowsContactEmailLink() =>
        (await ReadAsync("/about")).ShouldContain($"href=\"mailto:{SiteSettings.ContactEmail}\"");

    [Fact]
    public async Task About_Get_LinksContactForm() =>
        Html.Slice(await ReadAsync("/about"), "<section aria-labelledby=\"contact\">", "</section>")
            .ShouldContain("<a href=\"/contact\">contact form</a>", Case.Sensitive);

    [Fact]
    public async Task About_Get_PrivacyMentionsStoredContactMessages() =>
        Html.Slice(await ReadAsync("/about"), "id=\"privacy\"", "</section>").ShouldContain("we store the name, email address, company and");

    [Fact]
    public async Task About_Get_JsonLdHasAboutPage()
    {
        using var jsonLd = Html.JsonLd(await ReadAsync("/about"));

        Html.Nodes(jsonLd, "AboutPage").ShouldHaveSingleItem().GetProperty("url").GetString().ShouldBe("https://eorprovider.com/about");
    }

    // ---- not found ----

    [Theory]
    [InlineData("/no-such-page")]
    [InlineData("/not-found")]
    public async Task UnknownPath_Get_Returns404FriendlyNoIndexHtml(string url)
    {
        var response = await GetAsync(url);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("text/html");
        html.ShouldContain("Page not found</h1>");
        Html.Robots(html).ShouldBe("noindex, follow");
    }

    [Fact]
    public async Task UnknownApiPath_Get_Returns404WithEmptyBody()
    {
        var response = await GetAsync("/api/no-such-endpoint");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBeEmpty();
    }

    private Task<HttpResponseMessage> GetAsync(string url) =>
        _factory.CreateClient().GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);

    private async Task<string> ReadAsync(string url) =>
        await (await GetAsync(url)).Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
}
