using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using EorProvider.Api.Domain;
using EorProvider.Api.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Client;

namespace EorProvider.IntegrationTests.Features.Admin.SetProviderVisibility;

/// <summary>
/// A provider hidden with <c>PATCH /api/admin/providers/{id}/visibility</c> drops out of every public surface (API, pages, MCP,
/// SEO files, filter options, stats). Each test first sees Zeta on the surface, then hides it, so none passes vacuously; the PATCH
/// also has to evict the output cache for the second read to change. Seed: <see cref="SiteSeed"/>, Gamma and <see cref="Zeta"/>.
/// </summary>
public sealed partial class HiddenProviderPublicTests : IAsyncLifetime
{
    private const string ZetaSlug = "zeta-eor";

    private readonly ApiFactory _factory = new() { ImportApiKey = AdminClient.Key, RateLimitPermitPerMinute = 1000 };
    private int _zetaId;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        await _factory.SeedAsync(SiteSeed.Gamma);
        await _factory.SeedAsync(Zeta);
        _zetaId = await _factory.QueryAsync(db => db.Providers.Where(p => p.Slug == ZetaSlug).Select(p => p.Id).SingleAsync());
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    /// <summary>
    /// Zeta EOR (zeta-eor, $450, 50 countries, indexable): the only provider with a DE country row and the only one offering
    /// global payroll, so its filter options disappear with it.
    /// </summary>
    private static void Zeta(AppDbContext db) =>
        db.Providers.Add(new Provider
        {
            Name = "Zeta EOR",
            Slug = ZetaSlug,
            BasePriceUsd = 450,
            CountriesCovered = 50,
            EntityModel = EntityModel.Partner,
            Services =
            [
                new() { ServiceId = ServiceSeed.Id("employer-of-record") },
                new() { ServiceId = ServiceSeed.Id("global-payroll") },
            ],
            Countries = [new ProviderCountry { CountryCode = "DE", Coverage = CountryCoverage.Partner }],
            UpdatedAt = SiteSeed.BetaUpdated,
        });

    // ---- JSON API ----

    [Fact]
    public async Task ApiList_Hidden_LeavesOutProvider()
    {
        (await ReadAsync("/api/providers?pageSize=100")).ShouldContain(ZetaSlug);

        await HideAsync();

        var json = await ReadAsync("/api/providers?pageSize=100");
        json.ShouldNotContain(ZetaSlug);
        using var document = JsonDocument.Parse(json);
        document.RootElement.GetProperty("total").GetInt32().ShouldBe(5);
    }

    [Fact]
    public async Task ApiGet_Hidden_Returns404()
    {
        (await GetAsync($"/api/providers/{ZetaSlug}")).StatusCode.ShouldBe(HttpStatusCode.OK);

        await HideAsync();

        (await GetAsync($"/api/providers/{ZetaSlug}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ApiGetOther_Hidden_IsNoAlternative()
    {
        (await ReadAsync("/api/providers/beta-eor")).ShouldContain(ZetaSlug); // $450 is close to Beta's $599

        await HideAsync();

        (await ReadAsync("/api/providers/beta-eor")).ShouldNotContain(ZetaSlug);
    }

    // ---- pages ----

    [Fact]
    public async Task Listing_Hidden_LeavesOutRow()
    {
        Html.CellTexts(await ReadAsync("/"), "Provider").ShouldContain("Z Zeta EOR");

        await HideAsync();

        Html.CellTexts(await ReadAsync("/"), "Provider").ShouldNotContain("Z Zeta EOR");
    }

    [Fact]
    public async Task ProviderPage_Hidden_Returns404()
    {
        (await GetAsync($"/providers/{ZetaSlug}")).StatusCode.ShouldBe(HttpStatusCode.OK);

        await HideAsync();

        (await GetAsync($"/providers/{ZetaSlug}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Listing_Hidden_DropsItsOnlyCountryOption()
    {
        (await ReadAsync("/")).ShouldContain("<option value=\"DE\"", Case.Sensitive);

        await HideAsync();

        (await ReadAsync("/")).ShouldNotContain("<option value=\"DE\"", Case.Sensitive);
    }

    [Fact]
    public async Task Listing_Hidden_DropsItsOnlyServiceOption()
    {
        (await ReadAsync("/")).ShouldContain("id=\"f-service-global-payroll\"", Case.Sensitive);

        await HideAsync();

        (await ReadAsync("/")).ShouldNotContain("id=\"f-service-global-payroll\"", Case.Sensitive);
    }

    [Fact]
    public async Task Listing_Hidden_StatsCountOnlyVisibleProviders()
    {
        ProvidersListed(await ReadAsync("/")).ShouldBe("6");

        await HideAsync();

        ProvidersListed(await ReadAsync("/")).ShouldBe("5");
    }

    [Fact]
    public async Task ServicePage_Hidden_LeavesOutRow()
    {
        Table(await ReadAsync("/services/employer-of-record")).ShouldContain("Zeta EOR");

        await HideAsync();

        Table(await ReadAsync("/services/employer-of-record")).ShouldNotContain("Zeta EOR");
    }

    // ---- SEO files ----

    [Fact]
    public async Task Sitemap_Hidden_LeavesOutProviderPage()
    {
        (await ReadAsync("/sitemap.xml")).ShouldContain($"/providers/{ZetaSlug}");

        await HideAsync();

        (await ReadAsync("/sitemap.xml")).ShouldNotContain($"/providers/{ZetaSlug}");
    }

    [Fact]
    public async Task LlmsTxt_Hidden_LeavesOutProviderAndCount()
    {
        var before = await ReadAsync("/llms.txt");
        before.ShouldContain($"/providers/{ZetaSlug}");
        before.ShouldContain("> Neutral comparison of 6 ", Case.Sensitive);

        await HideAsync();

        var after = await ReadAsync("/llms.txt");
        after.ShouldNotContain($"/providers/{ZetaSlug}");
        after.ShouldNotContain("Zeta EOR");
        after.ShouldContain("> Neutral comparison of 5 ", Case.Sensitive);
    }

    // ---- MCP ----

    [Fact]
    public async Task McpSearch_Hidden_LeavesOutProvider()
    {
        await using var client = await Mcp.ConnectAsync(_factory);
        SearchSlugs(await SearchAsync(client)).ShouldContain(ZetaSlug);

        await HideAsync();

        SearchSlugs(await SearchAsync(client)).ShouldNotContain(ZetaSlug);
    }

    [Fact]
    public async Task McpGet_Hidden_IsError()
    {
        await using var client = await Mcp.ConnectAsync(_factory);
        Mcp.Structured(await GetToolAsync(client)).GetProperty("provider").GetProperty("slug").GetString().ShouldBe(ZetaSlug);

        await HideAsync();

        Mcp.Error(await GetToolAsync(client)).ShouldContain($"No provider with slug '{ZetaSlug}'", Case.Sensitive);
    }

    // ---- showing again ----

    [Fact]
    public async Task Show_AfterHide_RestoresPublicPages()
    {
        await HideAsync();
        (await GetAsync($"/providers/{ZetaSlug}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        await SetVisibleAsync(true);

        (await GetAsync($"/providers/{ZetaSlug}")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadAsync("/api/providers?pageSize=100")).ShouldContain(ZetaSlug);
        Html.CellTexts(await ReadAsync("/"), "Provider").ShouldContain("Z Zeta EOR");
    }

    [Fact]
    public async Task Hide_KeepsFactsInDatabase()
    {
        await HideAsync();

        var countries = await _factory.QueryAsync(db => db.ProviderCountries.IgnoreQueryFilters().CountAsync(c => c.ProviderId == _zetaId));
        countries.ShouldBe(1);
    }

    // ---- helpers ----

    private Task HideAsync() => SetVisibleAsync(false);

    private async Task SetVisibleAsync(bool isVisible)
    {
        var response = await new AdminApiClient(_factory)
            .SendAsync(HttpMethod.Patch, AdminApiClient.Providers($"/{_zetaId}/visibility"), new { isVisible });
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private Task<HttpResponseMessage> GetAsync(string url) =>
        _factory.CreateClient().GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);

    private async Task<string> ReadAsync(string url)
    {
        var response = await GetAsync(url);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, body);
        return body;
    }

    private static Task<ModelContextProtocol.Protocol.CallToolResult> SearchAsync(McpClient client) =>
        Mcp.CallAsync(client, "search_eor_providers", new Dictionary<string, object?> { ["pageSize"] = 50 });

    private static Task<ModelContextProtocol.Protocol.CallToolResult> GetToolAsync(McpClient client) =>
        Mcp.CallAsync(client, "get_eor_provider", new Dictionary<string, object?> { ["slug"] = ZetaSlug });

    private static List<string?> SearchSlugs(ModelContextProtocol.Protocol.CallToolResult result) =>
        Mcp.Structured(result).GetProperty("items").EnumerateArray().Select(i => i.GetProperty("slug").GetString()).ToList();

    private static string Table(string html) => Html.Slice(html, "<table", "</table>");

    private static string ProvidersListed(string html)
    {
        var match = ProvidersListedStat().Match(html);
        match.Success.ShouldBeTrue("stats card has no 'providers listed'");
        return Html.Text(match.Groups[1].Value);
    }

    [GeneratedRegex("<dt>providers listed</dt>\\s*<dd>(.*?)</dd>", RegexOptions.Singleline)]
    private static partial Regex ProvidersListedStat();
}
