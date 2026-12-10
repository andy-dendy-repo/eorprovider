using System.Net;
using EorProvider.IntegrationTests.Features.Admin;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Infrastructure.Web;

/// <summary>
/// Cross-cutting admin wiring: <c>no-store</c> and <c>noindex</c> headers, no analytics even when GA is configured, never output-cached,
/// and the secret path never leaks into public pages or SEO files. Seed: <see cref="SiteSeed"/>.
/// </summary>
public sealed class AdminSetupTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new()
    {
        AdminPath = AdminClient.Path,
        ImportApiKey = AdminClient.Key,
        GaMeasurementId = "G-TEST1234",
    };

    private AdminClient _admin = null!;
    private int _alphaId;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        _alphaId = await _factory.QueryAsync(db => db.Providers.Where(p => p.Slug == "alpha-eor").Select(p => p.Id).SingleAsync());
        _admin = await new AdminClient(_factory).SignedInAsync();
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    public static TheoryData<string> AdminPages() => ["", "providers/new", "providers/{alpha}", "providers/{alpha}/delete", "messages"];

    [Theory]
    [MemberData(nameof(AdminPages))]
    public async Task Get_AdminPage_HasNoStoreAndNoindexHeaders(string relative)
    {
        var response = await _admin.GetAsync(Url(relative));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        AssertAdminHeaders(response);
    }

    [Fact]
    public async Task Get_LoginAnonymous_HasNoStoreAndNoindexHeaders()
    {
        var anonymous = new AdminClient(_factory);

        var response = await anonymous.GetAsync(anonymous.Url("login"));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        AssertAdminHeaders(response);
    }

    [Fact]
    public async Task Post_WrongKey_HasNoStoreAndNoindexHeaders()
    {
        var response = await new AdminClient(_factory).LoginAsync("wrong-key");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        AssertAdminHeaders(response);
    }

    [Fact]
    public async Task Post_InvalidForm_HasNoStoreAndNoindexHeaders()
    {
        var response = await _admin.PostFormAsync(_admin.Url("providers/new"), [new("Form.Name", ""), new("Form.Slug", "")]);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        AssertAdminHeaders(response);
    }

    [Theory]
    [MemberData(nameof(AdminPages))]
    public async Task Get_AdminPageWithGaConfigured_HasNoAnalyticsOrConsent(string relative)
    {
        var html = await _admin.ReadAsync(Url(relative));

        html.ShouldNotContain("consent.js");
        html.ShouldNotContain("G-TEST1234");
        html.ShouldNotContain("consent-banner");
        html.ShouldNotContain("googletagmanager");
        Html.Robots(html).ShouldBe("noindex, nofollow");
    }

    [Fact]
    public async Task Get_LoginWithGaConfigured_HasNoAnalyticsOrConsent()
    {
        var anonymous = new AdminClient(_factory);

        var html = await anonymous.ReadAsync(anonymous.Url("login"));

        html.ShouldNotContain("consent.js");
        html.ShouldNotContain("G-TEST1234");
    }

    [Fact]
    public async Task Get_PublicHomeWithGaConfigured_StillHasConsentScript() =>
        (await _admin.ReadAsync("/")).ShouldContain("consent.js"); // proves the GA asserts above are not vacuous

    [Theory]
    [MemberData(nameof(AdminPages))]
    public async Task Get_AdminPageTwice_IsNotOutputCached(string relative)
    {
        await _admin.ReadAsync(Url(relative));

        var response = await _admin.GetAsync(Url(relative));

        response.Headers.Age.ShouldBeNull();
    }

    [Fact]
    public async Task Get_EditPageAfterDirectDbWrite_ShowsNewValue()
    {
        (await _admin.ReadAsync(Url("providers/{alpha}"))).ShouldNotContain("Alpha Direct");

        await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == _alphaId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Name, "Alpha Direct"), TestContext.Current.CancellationToken));

        (await _admin.ReadAsync(Url("providers/{alpha}"))).ShouldContain("Alpha Direct");
    }

    [Fact]
    public async Task Get_PublicPageAfterAdminVisit_DoesNotSetAdminCookieOrHeaders()
    {
        var response = await _admin.GetAsync("/");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.TryGetValues("X-Robots-Tag", out _).ShouldBeFalse();
        response.Headers.TryGetValues("Set-Cookie", out var cookies);
        (cookies ?? []).ShouldNotContain(c => c.StartsWith("eorprovider_admin=", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/robots.txt")]
    [InlineData("/sitemap.xml")]
    [InlineData("/llms.txt")]
    [InlineData("/about")]
    [InlineData("/providers/alpha-eor")]
    [InlineData("/not-found")]
    [InlineData("/openapi/v1.json")]
    public async Task Get_PublicResource_DoesNotRevealAdminPath(string url)
    {
        var anonymous = _factory.CreateClient();

        var response = await anonymous.GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);

        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldNotContain(AdminClient.Path);
    }

    [Fact]
    public async Task Get_UnknownAdminSubpath_Returns404Page()
    {
        var response = await _admin.GetAsync(Url("no-such-page"));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("no-such-page")]
    [InlineData("providers/999999")]
    [InlineData("providers/999999/delete")]
    public async Task Get_MissingAdminUrlWithGaConfigured_Is404WithoutAnalytics(string relative)
    {
        // The public not-found page loads consent.js; under the admin path it would send the secret URL to Google.
        var response = await _admin.GetAsync(Url(relative));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        html.ShouldNotContain("consent.js");
        html.ShouldNotContain("googletagmanager");
    }

    [Fact]
    public async Task Get_UnknownUpperCaseAdminSubpath_Is404WithoutAnalytics()
    {
        var response = await _admin.GetAsync("/" + AdminClient.Path.ToUpperInvariant() + "/no-such-page");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldNotContain("consent.js");
    }

    [Fact]
    public async Task Get_PublicMissingPage_StillRendersNotFoundPageWithConsent() =>
        (await _admin.ReadAsync("/providers/no-such-provider", HttpStatusCode.NotFound)).ShouldContain("consent.js"); // guard for the asserts above

    private string Url(string relative) => _admin.Url(relative.Replace("{alpha}", _alphaId.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal));

    private static void AssertAdminHeaders(HttpResponseMessage response)
    {
        response.Headers.CacheControl.ShouldNotBeNull();
        response.Headers.CacheControl.NoStore.ShouldBeTrue();
        response.Headers.CacheControl.Public.ShouldBeFalse();
        response.Headers.CacheControl.MaxAge.ShouldBeNull();
        response.Headers.GetValues("X-Robots-Tag").ShouldBe(["noindex, nofollow"]);
        response.Headers.GetValues("Referrer-Policy").ShouldBe(["no-referrer"]);
    }
}
