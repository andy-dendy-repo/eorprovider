using System.Net;
using System.Text.RegularExpressions;
using EorProvider.Api.Infrastructure.Database;
using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.IntegrationTests.Features.Shared;

/// <summary>
/// The shared layout (<c>Features/Shared/_Layout.cshtml</c>): header navigation and CTA, favicon, <c>&lt;main&gt;</c> class and footer.
/// Seed: <see cref="SiteSeed"/>, written before the first request (pages are output-cached).
/// </summary>
public sealed partial class LayoutTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new();

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    // ---- head ----

    [Theory]
    [InlineData("/")]
    [InlineData("/about")]
    public async Task Get_Page_LinksSvgFavicon(string url) =>
        (await ReadAsync(url)).ShouldContain("<link rel=\"icon\" href=\"/favicon.svg\" type=\"image/svg+xml\">", Case.Sensitive);

    [Fact]
    public async Task Favicon_Get_Returns200AsSvg()
    {
        var response = await GetAsync("/favicon.svg");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("image/svg+xml");
    }

    // ---- header ----

    [Fact]
    public async Task Home_Get_ProvidersLinkIsCurrentPage()
    {
        var nav = MainNav(await ReadAsync("/"));

        nav.ShouldContain("<a class=\"site-nav-link\" href=\"/\" aria-current=\"page\">Providers</a>", Case.Sensitive);
        Regex.Count(nav, "aria-current=").ShouldBe(1);
    }

    [Theory]
    [InlineData("/about")]
    [InlineData("/providers/alpha-eor")]
    public async Task OtherPage_Get_NoNavLinkIsCurrentPage(string url)
    {
        var nav = MainNav(await ReadAsync(url));

        nav.ShouldContain("<a class=\"site-nav-link\" href=\"/\">Providers</a>", Case.Sensitive);
        nav.ShouldNotContain("aria-current");
    }

    [Fact]
    public async Task ServicePage_Get_OnlyThatServiceLinkIsCurrentPage()
    {
        var nav = MainNav(await ReadAsync("/services/employer-of-record"));

        nav.ShouldContain("<a class=\"site-nav-link\" href=\"/\">Providers</a>", Case.Sensitive);
        CurrentLinks().Matches(nav).Select(m => m.Groups[1].Value).ShouldBe(["/services/employer-of-record"]);
    }

    [Fact]
    public async Task Get_Page_HeaderHasListingCtaToContactForm()
    {
        var nav = MainNav(await ReadAsync("/about"));

        nav.ShouldContain("href=\"/contact?topic=listing\">List your company</a>", Case.Sensitive);
    }

    [Fact]
    public async Task Get_Page_HeaderLinksServicesDevelopersAndAbout()
    {
        var links = Hrefs(MainNav(await ReadAsync("/about")));

        links.ShouldContain("/developers");
        links.ShouldContain("/about");
        foreach (var service in ServicePages.All)
        {
            links.ShouldContain(service.Path);
        }
    }

    // ---- main ----

    [Theory]
    [InlineData("/about")]
    [InlineData("/developers")]
    [InlineData("/providers/alpha-eor")]
    public async Task NonHomePage_Get_MainIsContainedPageBody(string url) =>
        (await ReadAsync(url)).ShouldContain(
            "<main id=\"main\" class=\"container site-container site-main page-body\" tabindex=\"-1\">", Case.Sensitive);

    // ---- footer ----

    [Fact]
    public async Task Get_Page_FooterLinksDeveloperResources()
    {
        var links = Hrefs(Footer(await ReadAsync("/about")));

        links.ShouldContain("/developers");
        links.ShouldContain("/llms.txt");
        links.ShouldContain("/swagger");
    }

    [Fact]
    public async Task Get_Page_FooterLinksAboutPrivacyAndContactEmail()
    {
        var links = Hrefs(Footer(await ReadAsync("/about")));

        links.ShouldContain("/about");
        links.ShouldContain("/about#privacy");
        links.ShouldContain($"mailto:{SiteSettings.ContactEmail}");
    }

    [Fact]
    public async Task Get_Page_FooterLinksContactForm() =>
        Hrefs(Footer(await ReadAsync("/about"))).ShouldContain("/contact");

    [Fact]
    public async Task Get_Page_FooterServicesNavLinksEveryServicePage()
    {
        var nav = Html.Slice(Footer(await ReadAsync("/about")), "<nav aria-label=\"Services\">", "</nav>");

        Hrefs(nav).ShouldBe(["/", .. ServicePages.All.Select(s => s.Path)]);
    }

    [Fact]
    public async Task Get_Page_FooterShowsCopyrightYear() =>
        Footer(await ReadAsync("/about")).ShouldContain($"&copy; {DateTime.UtcNow.Year} {SiteSettings.SiteName}", Case.Sensitive);

    [Fact]
    public async Task Home_Get_FooterShowsDataUpdatedTime() =>
        Footer(await ReadAsync("/")).ShouldContain("Data updated <time datetime=\"2026-11-20\">", Case.Sensitive);

    // ---- helpers ----

    private static string MainNav(string html) => Html.Slice(html, "<nav aria-label=\"Main\">", "</nav>");

    private static string Footer(string html) => Html.Slice(html, "<footer", "</footer>");

    private static List<string> Hrefs(string fragment) =>
        Href().Matches(fragment).Select(m => WebUtility.HtmlDecode(m.Groups[1].Value)).ToList();

    private Task<HttpResponseMessage> GetAsync(string url) =>
        _factory.CreateClient().GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);

    private async Task<string> ReadAsync(string url)
    {
        var response = await GetAsync(url);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, html);
        return html;
    }

    [GeneratedRegex("<a [^>]*href=\"([^\"]*)\"[^>]*aria-current=\"page\"")]
    private static partial Regex CurrentLinks();

    [GeneratedRegex("<a [^>]*href=\"([^\"]*)\"")]
    private static partial Regex Href();
}
