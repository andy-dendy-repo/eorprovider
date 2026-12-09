using System.Net;
using EorProvider.Api.Infrastructure.Web;

namespace EorProvider.IntegrationTests.Features.Admin.Login;

/// <summary><c>/{Admin:Path}/login</c>: key login with an admin cookie, ReturnUrl handling, antiforgery, rate limit and logout.</summary>
public sealed class LoginPageTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { AdminPath = AdminClient.Path, ImportApiKey = AdminClient.Key };

    public ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    // ---- configuration ----

    [Theory]
    [InlineData("/test-admin-path/login")]
    [InlineData("/test-admin-path/")]
    [InlineData("/test-admin-path/providers/new")]
    [InlineData("/Admin/Login/LoginPage")]
    [InlineData("/Admin/ListProviders/ListProvidersPage")]
    public async Task Get_PathNotConfigured_Returns404(string url)
    {
        await using var factory = new ApiFactory { ImportApiKey = AdminClient.Key };

        var response = await new AdminClient(factory).GetAsync(url);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Get_PathConfigured_DefaultPageRouteIsNotMapped()
    {
        var response = await new AdminClient(_factory).GetAsync("/Admin/Login/LoginPage");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Get_KeyNotConfigured_Returns404()
    {
        await using var factory = new ApiFactory { AdminPath = AdminClient.Path };

        var response = await new AdminClient(factory).GetAsync(new AdminClient(factory).Url("login"));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Post_KeyNotConfigured_IsRejectedWithoutCookie()
    {
        await using var factory = new ApiFactory { AdminPath = AdminClient.Path };
        var client = new AdminClient(factory);

        var response = await client.PostRawAsync(client.Url("login"), [new("Key", "")]);

        // No login form is served, so there is no antiforgery token: the POST stops at the antiforgery check (400).
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Headers.TryGetValues("Set-Cookie", out var cookies);
        (cookies ?? []).ShouldNotContain(c => c.StartsWith("eorprovider_admin=", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("api")]
    [InlineData("Providers")]
    [InlineData("short")]
    [InlineData("has/slash-in-it")]
    public async Task Start_InvalidPath_Fails(string path)
    {
        await using var factory = new ApiFactory { AdminPath = path };

        var error = Should.Throw<InvalidOperationException>(() => _ = factory.Server);

        error.Message.ShouldContain("Admin:Path");
    }

    // ---- anonymous access ----

    [Theory]
    [InlineData("")]
    [InlineData("providers/new")]
    [InlineData("providers/1")]
    [InlineData("providers/1/delete")]
    public async Task Get_AdminPageAnonymous_RedirectsToLoginWithReturnUrl(string relative)
    {
        var client = new AdminClient(_factory);

        var response = await client.GetAsync(client.Url(relative));

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldBe(
            client.Url("login") + "?ReturnUrl=" + Uri.EscapeDataString(client.Url(relative)));
    }

    [Fact]
    public async Task Get_Login_RendersFormWithoutSiteChrome()
    {
        var client = new AdminClient(_factory);

        var html = await client.ReadAsync(client.Url("login"));

        html.ShouldContain("<input name=\"__RequestVerificationToken\"");
        html.ShouldContain("type=\"password\"");
        Html.Robots(html).ShouldBe("noindex, nofollow");
    }

    // ---- login ----

    [Fact]
    public async Task Post_RightKey_RedirectsToAdminHomeAndSetsScopedCookie()
    {
        var client = new AdminClient(_factory);

        var response = await client.LoginAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldBe(client.Url());
        var cookie = AdminCookie(response);
        cookie.ShouldContain($"path={client.Root};", Case.Insensitive);
        cookie.ShouldContain("samesite=strict", Case.Insensitive);
        cookie.ShouldContain("httponly", Case.Insensitive);
        cookie.ShouldNotContain("secure;", Case.Insensitive); // plain http
    }

    [Fact]
    public async Task Post_RightKeyOverHttps_SetsSecureCookie()
    {
        var client = new AdminClient(_factory, baseAddress: new Uri("https://localhost"));

        var response = await client.LoginAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminCookie(response).ShouldContain("secure", Case.Insensitive);
    }

    [Fact]
    public async Task Post_RightKey_OpensAdminPages()
    {
        var client = await new AdminClient(_factory).SignedInAsync();

        var response = await client.GetAsync(client.Url());

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("wrong-key")]
    [InlineData("TEST-ADMIN-KEY")]
    [InlineData("test-admin-key ")]
    [InlineData("")]
    public async Task Post_WrongKey_Returns401WithErrorAndNoCookie(string key)
    {
        var client = new AdminClient(_factory);

        var response = await client.LoginAsync(key);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("Wrong key.");
        response.Headers.TryGetValues("Set-Cookie", out var cookies);
        (cookies ?? []).ShouldNotContain(c => c.StartsWith("eorprovider_admin=", StringComparison.Ordinal));
        (await client.GetAsync(client.Url())).StatusCode.ShouldBe(HttpStatusCode.Redirect);
    }

    [Fact]
    public async Task Post_WithoutAntiforgeryToken_Returns400AndNoCookie()
    {
        var client = new AdminClient(_factory);
        await client.ReadAsync(client.Url("login")); // antiforgery cookie, but the token is not posted

        var response = await client.PostRawAsync(client.Url("login"), [new("Key", AdminClient.Key)]);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Headers.TryGetValues("Set-Cookie", out var cookies);
        (cookies ?? []).ShouldNotContain(c => c.StartsWith("eorprovider_admin=", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Post_TokenFromAnotherClient_Returns400()
    {
        var other = new AdminClient(_factory);
        var token = await other.TokenAsync(other.Url("login"));
        var client = new AdminClient(_factory);
        await client.ReadAsync(client.Url("login"));

        var response = await client.PostRawAsync(client.Url("login"), [new("Key", AdminClient.Key), new("__RequestVerificationToken", token)]);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    // ---- ReturnUrl ----

    [Theory]
    [InlineData("/test-admin-path/providers/new")]
    [InlineData("/test-admin-path/?q=alpha")]
    [InlineData("/test-admin-path")]
    public async Task Post_AdminReturnUrl_RedirectsThere(string returnUrl)
    {
        var response = await new AdminClient(_factory).LoginAsync(returnUrl: returnUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldBe(returnUrl);
    }

    [Theory]
    [InlineData("//evil.com")]
    [InlineData("//evil.com/test-admin-path/")]
    [InlineData("/\\evil.com")]
    [InlineData("https://evil.com/test-admin-path/")]
    [InlineData("http://localhost/test-admin-path/")]
    [InlineData("/about")]
    [InlineData("/test-admin-pathX")]
    [InlineData("/TEST-ADMIN-PATH/")]
    public async Task Post_NonAdminReturnUrl_RedirectsToAdminHome(string returnUrl)
    {
        var client = new AdminClient(_factory);

        var response = await client.LoginAsync(returnUrl: returnUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldBe(client.Url());
    }

    // ---- rate limit ----

    [Fact]
    public async Task Post_PastLimit_Returns429WithRetryAfter()
    {
        var client = new AdminClient(_factory);
        for (var i = 0; i < SiteRateLimits.AdminLoginPermitPerMinute; i++)
        {
            (await client.PostRawAsync(client.Url("login"), [new("Key", "guess")])).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        var response = await client.PostRawAsync(client.Url("login"), [new("Key", "guess")]);

        response.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        var retryAfter = response.Headers.RetryAfter?.Delta;
        retryAfter.ShouldNotBeNull();
        retryAfter.Value.ShouldBeGreaterThanOrEqualTo(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task Post_PastLimitWithRightKey_StillReturns429()
    {
        var client = new AdminClient(_factory);
        var token = await client.TokenAsync(client.Url("login"));
        for (var i = 0; i < SiteRateLimits.AdminLoginPermitPerMinute; i++)
        {
            await client.PostRawAsync(client.Url("login"), [new("Key", "guess"), new("__RequestVerificationToken", token)]);
        }

        var response = await client.PostRawAsync(client.Url("login"), [new("Key", AdminClient.Key), new("__RequestVerificationToken", token)]);

        response.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task Post_OtherClientIpAfterOneIsLimited_IsNotLimited()
    {
        var client = new AdminClient(_factory);
        client.Http.DefaultRequestHeaders.Add("CF-Connecting-IP", "203.0.113.1");
        for (var i = 0; i < SiteRateLimits.AdminLoginPermitPerMinute; i++)
        {
            await client.PostRawAsync(client.Url("login"), [new("Key", "guess")]);
        }

        var other = new AdminClient(_factory);
        other.Http.DefaultRequestHeaders.Add("CF-Connecting-IP", "198.51.100.7");
        var response = await other.LoginAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
    }

    [Fact]
    public async Task Get_ManyTimes_IsNotLimited()
    {
        var client = new AdminClient(_factory);

        for (var i = 0; i <= SiteRateLimits.AdminLoginPermitPerMinute + 1; i++)
        {
            (await client.GetAsync(client.Url("login"))).StatusCode.ShouldBe(HttpStatusCode.OK);
        }
    }

    // ---- logout ----

    [Fact]
    public async Task PostLogout_SignedIn_RedirectsToLoginAndClosesAdmin()
    {
        var client = await new AdminClient(_factory).SignedInAsync();

        var response = await client.PostFormAsync(client.Url("login?handler=Logout"), [], client.Url());

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldBe(client.Url("login"));
        (await client.GetAsync(client.Url())).StatusCode.ShouldBe(HttpStatusCode.Redirect);
    }

    [Fact]
    public async Task PostLogout_WithoutAntiforgeryToken_Returns400AndStaysSignedIn()
    {
        var client = await new AdminClient(_factory).SignedInAsync();

        var response = await client.PostRawAsync(client.Url("login?handler=Logout"), []);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.GetAsync(client.Url())).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static string AdminCookie(HttpResponseMessage response)
    {
        response.Headers.TryGetValues("Set-Cookie", out var cookies).ShouldBeTrue("response sets no cookie");
        return cookies!.Single(c => c.StartsWith("eorprovider_admin=", StringComparison.Ordinal));
    }
}
