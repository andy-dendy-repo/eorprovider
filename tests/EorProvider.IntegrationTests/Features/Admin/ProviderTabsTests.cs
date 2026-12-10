using System.Net;

namespace EorProvider.IntegrationTests.Features.Admin;

/// <summary>Every provider tab of the admin: login required, 404 for an unknown provider, header and active tab. Seed: <see cref="SiteSeed"/>.</summary>
public sealed class ProviderTabsTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { AdminPath = AdminClient.Path, ImportApiKey = AdminClient.Key };
    private int _alphaId;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        _alphaId = await AdminApiClient.IdAsync(_factory, "alpha-eor");
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    public static TheoryData<string> Tabs() => ["", "/services", "/prices", "/countries", "/terms", "/ratings", "/aliases"];

    [Theory]
    [MemberData(nameof(Tabs))]
    public async Task Get_Anonymous_RedirectsToLogin(string tab)
    {
        var anonymous = new AdminClient(_factory);

        var response = await anonymous.GetAsync(anonymous.Url($"providers/{_alphaId}{tab}"));

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldStartWith(anonymous.Url("login"), Case.Sensitive);
    }

    [Theory]
    [MemberData(nameof(Tabs))]
    public async Task Get_SignedIn_RendersHeaderWithThisTabActive(string tab)
    {
        var admin = await new AdminClient(_factory).SignedInAsync();
        var url = admin.Url($"providers/{_alphaId}{tab}");

        var html = await admin.ReadAsync(url);

        html.ShouldContain($"aria-current=\"page\" href=\"{url}\"", Case.Sensitive);
        html.ShouldContain("href=\"/providers/alpha-eor\"", Case.Sensitive);
        html.ShouldContain($"href=\"{admin.Url($"providers/{_alphaId}/delete")}\"", Case.Sensitive);
        html.ShouldContain(">Hide</button>", Case.Sensitive);
    }

    [Theory]
    [MemberData(nameof(Tabs))]
    public async Task Get_UnknownProvider_Returns404(string tab)
    {
        var admin = await new AdminClient(_factory).SignedInAsync();

        (await admin.GetAsync(admin.Url($"providers/999999{tab}"))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Theory]
    [MemberData(nameof(Tabs))]
    public async Task Get_SignedIn_IsNeverCached(string tab)
    {
        var admin = await new AdminClient(_factory).SignedInAsync();

        var response = await admin.GetAsync(admin.Url($"providers/{_alphaId}{tab}"));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl?.NoStore.ShouldBe(true);
    }
}
