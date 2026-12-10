using System.Net;
using System.Text.Json;
using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin.ProviderVisibility;

/// <summary>
/// A provider hidden through <c>PATCH /api/admin/providers/{id}/visibility</c> disappears from every public surface (API, pages,
/// filter options, SEO files, MCP tools, stats) and comes back when shown; the admin still sees it. Seed: <see cref="SiteSeed"/>
/// plus Gamma, with Alpha as the only provider covering US and offering PEO, so the filter options depend on it alone.
/// Each test reads the public surface once before hiding, so a stale cached copy would fail it.
/// </summary>
public sealed class HiddenProviderPublicTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { ImportApiKey = AdminClient.Key, AdminPath = AdminClient.Path, RateLimitPermitPerMinute = 1000 };
    private AdminApiClient _api = null!;
    private HttpClient _public = null!;
    private int _alphaId;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        await _factory.SeedAsync(SiteSeed.Gamma);
        _alphaId = await AdminApiClient.IdAsync(_factory, "alpha-eor");
        await _factory.SeedAsync(db => db.ProviderServices.Add(new ProviderService { ProviderId = _alphaId, ServiceId = ServiceSeed.Id("peo") }));
        _api = new AdminApiClient(_factory);
        _public = _factory.CreateClient();
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task ApiList_Hidden_ExcludesProviderAndCountsIt()
    {
        (await ApiSlugsAsync()).ShouldContain("alpha-eor"); // premise and cache warm-up

        await HideAsync();

        var body = JsonDocument.Parse(await ReadAsync("/api/providers")).RootElement;
        body.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("slug").GetString()).ShouldNotContain("alpha-eor");
        body.GetProperty("total").GetInt32().ShouldBe(4);
    }

    [Fact]
    public async Task ApiListCountryFilter_Hidden_FindsNothing()
    {
        await HideAsync();

        JsonDocument.Parse(await ReadAsync("/api/providers?country=US")).RootElement.GetProperty("total").GetInt32().ShouldBe(0);
    }

    [Theory]
    [InlineData("/api/providers/alpha-eor")]
    [InlineData("/providers/alpha-eor")]
    public async Task ProviderPageAndApi_Hidden_Return404(string url)
    {
        await ReadAsync(url);

        await HideAsync();

        (await GetAsync(url)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task HomePage_Hidden_DropsRowFilterOptionsAndStats()
    {
        var before = await ReadAsync("/");
        before.ShouldContain("name=\"country\" value=\"US\"", Case.Sensitive); // premise: Alpha is the only provider covering US
        before.ShouldContain("id=\"f-service-peo\"", Case.Sensitive); // premise: Alpha is the only provider offering PEO
        before.ShouldContain("5 EOR providers compared");

        await HideAsync();

        var html = await ReadAsync("/");
        html.ShouldNotContain("Alpha EOR");
        html.ShouldNotContain("alpha-eor");
        html.ShouldNotContain("name=\"country\" value=\"US\"", Case.Sensitive);
        html.ShouldNotContain("id=\"f-service-peo\"", Case.Sensitive);
        html.ShouldContain("4 EOR providers compared");
    }

    [Fact]
    public async Task ServicePage_Hidden_DropsProvider()
    {
        (await ReadAsync("/services/employer-of-record")).ShouldContain("Alpha EOR");

        await HideAsync();

        (await ReadAsync("/services/employer-of-record")).ShouldNotContain("Alpha EOR");
    }

    [Fact]
    public async Task Sitemap_Hidden_DropsProviderPage()
    {
        (await ReadAsync("/sitemap.xml")).ShouldContain("/providers/alpha-eor<");

        await HideAsync();

        (await ReadAsync("/sitemap.xml")).ShouldNotContain("/providers/alpha-eor");
    }

    [Fact]
    public async Task LlmsTxt_Hidden_DropsProvider()
    {
        (await ReadAsync("/llms.txt")).ShouldContain("Alpha EOR");

        await HideAsync();

        (await ReadAsync("/llms.txt")).ShouldNotContain("Alpha EOR");
    }

    [Fact]
    public async Task McpTools_Hidden_DoNotReturnProvider()
    {
        await HideAsync();
        await using var client = await Mcp.ConnectAsync(_factory);

        var search = Mcp.Structured(await Mcp.CallAsync(client, "search_eor_providers"));
        search.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("slug").GetString()).ShouldNotContain("alpha-eor");
        Mcp.Error(await Mcp.CallAsync(client, "get_eor_provider", new Dictionary<string, object?> { ["slug"] = "alpha-eor" }))
            .ShouldContain("alpha-eor");
        JsonSerializer.Serialize(Mcp.Structured(await Mcp.CallAsync(client, "list_eor_countries"))).ShouldNotContain("\"US\"", Case.Sensitive);
    }

    [Fact]
    public async Task McpGet_Visible_ReturnsProvider()
    {
        // Control for the hidden case: the same call succeeds while the provider is visible.
        await using var client = await Mcp.ConnectAsync(_factory);

        Mcp.Structured(await Mcp.CallAsync(client, "get_eor_provider", new Dictionary<string, object?> { ["slug"] = "alpha-eor" }))
            .GetProperty("provider").GetProperty("name").GetString().ShouldBe("Alpha EOR");
    }

    [Fact]
    public async Task Show_AfterHide_RestoresEverywhere()
    {
        await HideAsync();
        (await GetAsync("/providers/alpha-eor")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        await AdminApiClient.JsonAsync(await _api.PatchAsync($"/{_alphaId}/visibility", new { isVisible = true }));

        (await ReadAsync("/providers/alpha-eor")).ShouldContain("Alpha EOR");
        (await ApiSlugsAsync()).ShouldContain("alpha-eor");
        (await ReadAsync("/sitemap.xml")).ShouldContain("/providers/alpha-eor<");
        (await ReadAsync("/")).ShouldContain("name=\"country\" value=\"US\"", Case.Sensitive);
    }

    [Fact]
    public async Task Hidden_FactsStayStoredAndAdminSeesThem()
    {
        await HideAsync();

        (await _factory.QueryAsync(db => db.ProviderPrices.CountAsync(p => p.ProviderId == _alphaId))).ShouldBe(0); // filtered
        (await _factory.QueryAsync(db => db.ProviderPrices.IgnoreQueryFilters().CountAsync(p => p.ProviderId == _alphaId))).ShouldBe(1);
        (await AdminApiClient.JsonAsync(await _api.GetAsync($"/{_alphaId}/prices"))).GetArrayLength().ShouldBe(1);
        var list = await AdminApiClient.JsonAsync(await _api.GetAsync("?q=alpha"));
        list.GetProperty("items")[0].GetProperty("isVisible").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task AdminHome_Hidden_ShowsHiddenBadgeAndShowButton()
    {
        await HideAsync();
        var admin = await new AdminClient(_factory).SignedInAsync();

        var html = await admin.ReadAsync(admin.Url());

        var row = Html.Slice(html, "Alpha EOR", "</tr>");
        row.ShouldContain(">Hidden</span>", Case.Sensitive);
        row.ShouldContain(">Show</button>", Case.Sensitive);
    }

    private async Task HideAsync() =>
        (await AdminApiClient.JsonAsync(await _api.PatchAsync($"/{_alphaId}/visibility", new { isVisible = false })))
            .GetProperty("isVisible").GetBoolean().ShouldBeFalse();

    private async Task<List<string?>> ApiSlugsAsync() =>
        [.. JsonDocument.Parse(await ReadAsync("/api/providers")).RootElement.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("slug").GetString())];

    private Task<HttpResponseMessage> GetAsync(string url) =>
        _public.GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);

    private async Task<string> ReadAsync(string url)
    {
        var response = await GetAsync(url);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, url);
        return body;
    }
}
