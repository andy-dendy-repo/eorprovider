using System.Net;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin.ProviderVisibility;

/// <summary>
/// <c>POST /{Admin:Path}/providers/{id}/visibility</c>: the Show/Hide buttons. Redirects to an admin <c>returnUrl</c> only (never
/// off-site or to a public page) with a notice. Seed: <see cref="SiteSeed"/>.
/// </summary>
public sealed class ProviderVisibilityPageTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { AdminPath = AdminClient.Path, ImportApiKey = AdminClient.Key };
    private AdminClient _admin = null!;
    private int _alphaId;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        _alphaId = await AdminApiClient.IdAsync(_factory, "alpha-eor");
        _admin = await new AdminClient(_factory).SignedInAsync();
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    private string ActionUrl => _admin.Url($"providers/{_alphaId}/visibility");

    [Fact]
    public async Task Post_HideFromProviderTab_HidesAndRedirectsBackWithNotice()
    {
        var tab = _admin.Url($"providers/{_alphaId}/prices");

        var response = await PostAsync("false", tab);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldBe(tab + "?notice=hidden");
        (await IsVisibleAsync()).ShouldBeFalse();
        var html = await _admin.ReadAsync(AdminClient.Location(response));
        html.ShouldContain("The provider is hidden from the public site.");
        html.ShouldContain(">Hidden</span>", Case.Sensitive);
    }

    [Fact]
    public async Task Post_ShowFromAdminListPage_AppendsNoticeToQuery()
    {
        await PostAsync("false", _admin.Url());
        var list = _admin.Url() + "?q=alpha";

        var response = await PostAsync("true", list);

        AdminClient.Location(response).ShouldBe(list + "&notice=shown");
        (await IsVisibleAsync()).ShouldBeTrue();
    }

    [Theory]
    [InlineData("https://evil.example/")]
    [InlineData("//evil.example/")]
    [InlineData("/\\evil.example/")]
    [InlineData("/providers/alpha-eor")]
    [InlineData("/test-admin-path-other")]
    [InlineData("/test-admin-path/../providers/alpha-eor")]
    [InlineData("")]
    public async Task Post_NonAdminReturnUrl_RedirectsToAdminHome(string returnUrl)
    {
        var response = await PostAsync("false", returnUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldBe(_admin.Url() + "?notice=hidden");
        (await IsVisibleAsync()).ShouldBeFalse();
    }

    [Fact]
    public async Task Post_MissingIsVisible_Returns400AndKeepsVisible()
    {
        var response = await _admin.PostFormAsync(ActionUrl, [new("returnUrl", _admin.Url())], _admin.Url());

        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, html);
        html.ShouldContain("Required: true or false.");
        (await IsVisibleAsync()).ShouldBeTrue();
    }

    [Fact]
    public async Task Post_UnknownProvider_Returns404() =>
        (await _admin.PostFormAsync(_admin.Url("providers/999999/visibility"), [new("Input.IsVisible", "false")], _admin.Url()))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);

    [Fact]
    public async Task Get_RedirectsToCoreTab()
    {
        var response = await _admin.GetAsync(ActionUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldBe(_admin.Url($"providers/{_alphaId}"));
    }

    [Fact]
    public async Task Post_Anonymous_RedirectsToLoginAndKeepsVisible()
    {
        var anonymous = new AdminClient(_factory);

        var response = await anonymous.PostRawAsync(ActionUrl, [new("Input.IsVisible", "false")]);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldStartWith(anonymous.Url("login"), Case.Sensitive);
        (await IsVisibleAsync()).ShouldBeTrue();
    }

    [Fact]
    public async Task Post_WithoutAntiforgeryToken_Returns400() =>
        (await _admin.PostRawAsync(ActionUrl, [new("Input.IsVisible", "false")])).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

    [Fact]
    public async Task AdminList_HideButton_PostsToVisibilityWithReturnUrl()
    {
        var html = await _admin.ReadAsync(_admin.Url());

        html.ShouldContain($"action=\"{ActionUrl}\"", Case.Sensitive);
        html.ShouldContain("name=\"Input.IsVisible\" value=\"false\"", Case.Sensitive);
        html.ShouldContain($"name=\"returnUrl\" value=\"{_admin.Url()}", Case.Sensitive);
    }

    private Task<HttpResponseMessage> PostAsync(string isVisible, string returnUrl) =>
        _admin.PostFormAsync(ActionUrl, [new("Input.IsVisible", isVisible), new("returnUrl", returnUrl)], _admin.Url());

    private Task<bool> IsVisibleAsync() =>
        _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().Where(p => p.Id == _alphaId).Select(p => p.IsVisible).SingleAsync());
}
