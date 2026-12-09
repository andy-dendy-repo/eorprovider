using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin.SetProviderVisibility;

/// <summary>
/// The Hide/Show buttons: <c>POST /{Admin:Path}/providers/{id}/visibility</c> (antiforgery) and how the admin list and edit page show
/// the state. Seed: <see cref="SiteSeed"/>.
/// </summary>
public sealed partial class SetProviderVisibilityPageTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { AdminPath = AdminClient.Path, ImportApiKey = AdminClient.Key };
    private AdminClient _admin = null!;
    private int _betaId;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        _betaId = await _factory.QueryAsync(db => db.Providers.Where(p => p.Slug == "beta-eor").Select(p => p.Id).SingleAsync());
        _admin = await new AdminClient(_factory).SignedInAsync();
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    // ---- POST ----

    [Fact]
    public async Task Post_Hide_HidesProvider()
    {
        var response = await PostAsync(isVisible: false);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        (await IsVisibleAsync()).ShouldBeFalse();
    }

    [Fact]
    public async Task Post_ShowAfterHide_ShowsProvider()
    {
        await PostAsync(isVisible: false);

        await PostAsync(isVisible: true);

        (await IsVisibleAsync()).ShouldBeTrue();
    }

    [Fact]
    public async Task Post_NoReturnUrl_RedirectsToEditPage()
    {
        var response = await PostAsync(isVisible: false);

        AdminClient.Location(response).ShouldBe(_admin.Url($"providers/{_betaId}"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("?q=beta&p=1")]
    [InlineData("providers/1")]
    public async Task Post_AdminReturnUrl_RedirectsThere(string relative)
    {
        var returnUrl = _admin.Url(relative);

        var response = await PostAsync(isVisible: false, returnUrl);

        AdminClient.Location(response).ShouldBe(returnUrl);
    }

    [Theory]
    [InlineData("https://evil.example/")]
    [InlineData("//evil.example/test-admin-path/")]
    [InlineData("/providers/beta-eor")]
    [InlineData("/")]
    [InlineData("/test-admin-path/../providers/beta-eor")]
    [InlineData("/test-admin-path-other/")]
    public async Task Post_NonAdminReturnUrl_RedirectsToEditPage(string returnUrl)
    {
        var response = await PostAsync(isVisible: false, returnUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldBe(_admin.Url($"providers/{_betaId}"));
    }

    [Fact]
    public async Task Post_UnknownId_Returns404()
    {
        var response = await _admin.PostFormAsync(_admin.Url("providers/999999/visibility"), [new("isVisible", "false")], _admin.Url());

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Post_WithoutToken_Returns400AndChangesNothing()
    {
        var response = await _admin.PostRawAsync(Url(), [new("isVisible", "false")]);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await IsVisibleAsync()).ShouldBeTrue();
    }

    [Fact]
    public async Task Post_Anonymous_RedirectsToLoginAndChangesNothing()
    {
        var anonymous = new AdminClient(_factory);

        var response = await anonymous.PostRawAsync(Url(), [new("isVisible", "false")]);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldStartWith(_admin.Url("login"));
        (await IsVisibleAsync()).ShouldBeTrue();
    }

    [Fact]
    public async Task Get_Returns404()
    {
        var response = await _admin.GetAsync(Url());

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Post_Hide_PublicPageIsGoneAtOnce()
    {
        var client = _factory.CreateClient();
        (await client.GetAsync(new Uri("/providers/beta-eor", UriKind.Relative), TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.OK); // cached now

        await PostAsync(isVisible: false);

        (await client.GetAsync(new Uri("/providers/beta-eor", UriKind.Relative), TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    // ---- list page ----

    [Fact]
    public async Task List_HiddenProvider_ShowsHiddenBadgeOnItsRowOnly()
    {
        await PostAsync(isVisible: false);

        var rows = Rows(await _admin.ReadAsync(_admin.Url()));

        rows.Where(r => r.Contains("Hidden</span>", StringComparison.Ordinal)).ShouldHaveSingleItem().ShouldContain("Beta EOR");
    }

    [Fact]
    public async Task List_HiddenProvider_HasShowButtonOthersHide()
    {
        await PostAsync(isVisible: false);

        var rows = Rows(await _admin.ReadAsync(_admin.Url()));

        var beta = rows.Single(r => r.Contains("Beta EOR", StringComparison.Ordinal));
        beta.ShouldContain("name=\"isVisible\" value=\"true\"", Case.Sensitive);
        beta.ShouldContain(">Show</button>", Case.Sensitive);
        rows.Where(r => r != beta).ShouldAllBe(r => r.Contains(">Hide</button>", StringComparison.Ordinal));
    }

    [Fact]
    public async Task List_VisibilityForm_ReturnsToCurrentListPage()
    {
        var html = await _admin.ReadAsync(_admin.Url() + "?q=beta");

        Rows(html).ShouldHaveSingleItem().ShouldContain($"name=\"returnUrl\" value=\"{_admin.Url()}?q=beta", Case.Sensitive);
    }

    // ---- edit page ----

    [Fact]
    public async Task Edit_HiddenProvider_ShowsHiddenStateAndShowButton()
    {
        await PostAsync(isVisible: false);

        var html = await _admin.ReadAsync(_admin.Url($"providers/{_betaId}"));

        html.ShouldContain("<span class=\"badge text-bg-secondary\">Hidden</span>", Case.Sensitive);
        html.ShouldContain(">Show</button>", Case.Sensitive);
        html.ShouldContain("Hidden: no public page", Case.Sensitive);
    }

    [Fact]
    public async Task Edit_VisibleProvider_ShowsVisibleStateAndHideButton()
    {
        var html = await _admin.ReadAsync(_admin.Url($"providers/{_betaId}"));

        html.ShouldContain("<span class=\"badge text-bg-success\">Visible</span>", Case.Sensitive);
        html.ShouldContain(">Hide</button>", Case.Sensitive);
        html.ShouldNotContain("Hidden: no public page", Case.Sensitive);
    }

    [Fact]
    public async Task Edit_LinksFactPagesWithCounts()
    {
        var alphaId = await _factory.QueryAsync(db => db.Providers.Where(p => p.Slug == "alpha-eor").Select(p => p.Id).SingleAsync());

        var html = await _admin.ReadAsync(_admin.Url($"providers/{alphaId}"));

        foreach (var (kind, label) in new[] { ("countries", "Countries (1)"), ("prices", "Prices (1)"), ("terms", "Terms (1)"), ("ratings", "Ratings (0)"), ("aliases", "Aliases (1)") })
        {
            html.ShouldContain($"href=\"{_admin.Url($"providers/{alphaId}/{kind}")}\">{label}</a>", Case.Sensitive);
        }
    }

    // ---- helpers ----

    private string Url() => _admin.Url($"providers/{_betaId}/visibility");

    private Task<HttpResponseMessage> PostAsync(bool isVisible, string? returnUrl = null)
    {
        List<KeyValuePair<string, string>> fields = [new("isVisible", isVisible ? "true" : "false")];
        if (returnUrl is not null)
        {
            fields.Add(new("returnUrl", returnUrl));
        }

        return _admin.PostFormAsync(Url(), fields, _admin.Url());
    }

    private Task<bool> IsVisibleAsync() =>
        _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().Where(p => p.Id == _betaId).Select(p => p.IsVisible).SingleAsync());

    private static List<string> Rows(string html) =>
        TableRow().Matches(Html.Slice(html, "<tbody>", "</tbody>")).Select(m => m.Value).ToList();

    [GeneratedRegex("<tr>.*?</tr>", RegexOptions.Singleline)]
    private static partial Regex TableRow();
}
