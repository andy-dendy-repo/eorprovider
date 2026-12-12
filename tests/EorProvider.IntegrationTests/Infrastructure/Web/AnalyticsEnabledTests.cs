using System.Net;
using System.Text.RegularExpressions;

namespace EorProvider.IntegrationTests.Infrastructure.Web;

/// <summary>Analytics on (valid <c>Analytics:GaMeasurementId</c>): consent script, hidden banner and Cookie settings; Google loads only client-side after consent.</summary>
public sealed partial class AnalyticsEnabledTests : IAsyncLifetime
{
    private const string MeasurementId = "G-TEST1234";

    private readonly ApiFactory _factory = new() { GaMeasurementId = MeasurementId };

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Theory]
    [InlineData("/")]
    [InlineData("/providers/alpha-eor")]
    public async Task Get_Page_HasVersionedConsentScriptWithMeasurementId(string url)
    {
        var script = ConsentScript().Match(await ReadAsync(url));

        script.Success.ShouldBeTrue("page has no consent.js script");
        script.Value.ShouldContain("src=\"/js/consent.js?v=", Case.Sensitive);
        script.Value.ShouldContain($"data-ga-id=\"{MeasurementId}\"", Case.Sensitive);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/providers/alpha-eor")]
    public async Task Get_Page_HasHiddenConsentBannerAndCookieSettings(string url)
    {
        var html = await ReadAsync(url);

        html.ShouldContain("<div id=\"consent-banner\"");
        ConsentBanner().IsMatch(html).ShouldBeTrue("consent banner is not hidden by default");
        html.ShouldContain("data-consent=\"granted\"");
        html.ShouldContain("data-consent=\"denied\"");
        html.ShouldContain("<span data-consent-settings hidden>");
        html.ShouldContain(">Cookie settings</button>");
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/providers/alpha-eor")]
    [InlineData("/about")]
    public async Task Get_Page_DoesNotLoadGoogleFromServerHtml(string url) =>
        (await ReadAsync(url)).ShouldNotContain("googletagmanager");

    [Fact]
    public async Task ProviderPage_Get_WebsiteLinkHasClickEventAttributes()
    {
        var html = await ReadAsync("/providers/alpha-eor");

        html.ShouldContain(
            "<a class=\"btn btn-primary\" href=\"https://alpha.example\" rel=\"noopener\" data-ga-event=\"provider_website_click\" data-ga-provider=\"alpha-eor\">",
            Case.Sensitive);
    }

    [Fact]
    public async Task About_Get_HasPrivacySectionDescribingConsent()
    {
        var html = await ReadAsync("/about");

        html.ShouldContain("id=\"privacy\"");
        html.ShouldContain("With your consent, this site uses Google Analytics");
        html.ShouldNotContain("This site uses no analytics");
    }

    [Fact]
    public async Task ConsentScript_Get_Returns200AsJavaScript()
    {
        var response = await _factory.CreateClient().GetAsync(new Uri("/js/consent.js", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBeOneOf("text/javascript", "application/javascript");
    }

    private async Task<string> ReadAsync(string url)
    {
        var response = await _factory.CreateClient().GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }

    [GeneratedRegex("<script[^>]*consent\\.js[^>]*>")]
    private static partial Regex ConsentScript();

    [GeneratedRegex("<div id=\"consent-banner\"[^>]*\\shidden>")]
    private static partial Regex ConsentBanner();
}
