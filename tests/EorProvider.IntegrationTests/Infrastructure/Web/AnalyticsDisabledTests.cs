using System.Net;

namespace EorProvider.IntegrationTests.Infrastructure.Web;

/// <summary>Analytics off (unset or invalid <c>Analytics:GaMeasurementId</c>): no consent script, banner or Google tag; /about says so.</summary>
public sealed class AnalyticsDisabledTests
{
    [Theory]
    [InlineData(null, "/")]
    [InlineData(null, "/providers/alpha-eor")]
    [InlineData("UA-123456-1", "/")]
    [InlineData("G-TEST\"><script>", "/providers/alpha-eor")]
    public async Task Get_Page_HasNoAnalyticsMarkup(string? measurementId, string url)
    {
        var html = await ReadAsync(measurementId, url);

        html.ShouldNotContain("consent.js");
        html.ShouldNotContain("consent-banner");
        html.ShouldNotContain("Cookie settings");
        html.ShouldNotContain("googletagmanager");
    }

    [Theory]
    [InlineData(null, "/")]
    [InlineData(null, "/about")]
    [InlineData("UA-123456-1", "/providers/alpha-eor")]
    public async Task Get_Page_StillLoadsVersionedNavScript(string? measurementId, string url) =>
        (await ReadAsync(measurementId, url)).ShouldContain("<script src=\"/js/nav.js?v=", Case.Sensitive);

    [Theory]
    [InlineData(null)]
    [InlineData("UA-123456-1")]
    public async Task About_Get_SaysNoAnalytics(string? measurementId)
    {
        var html = await ReadAsync(measurementId, "/about");

        html.ShouldContain("id=\"privacy\"");
        html.ShouldContain("This site uses no analytics or tracking cookies.");
        html.ShouldNotContain("Google Analytics");
    }

    private static async Task<string> ReadAsync(string? measurementId, string url)
    {
        await using var factory = new ApiFactory { GaMeasurementId = measurementId };
        _ = factory.Server; // starts the app, which migrates the database
        await factory.SeedAsync(SiteSeed.Providers);

        var response = await factory.CreateClient().GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }
}
