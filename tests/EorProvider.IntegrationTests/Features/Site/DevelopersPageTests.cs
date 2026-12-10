using System.Net;
using System.Text.RegularExpressions;
using EorProvider.Api.Features.Site.Developers;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EorProvider.IntegrationTests.Features.Site;

/// <summary>/developers (API and MCP server docs), the layout links to it, and GET /mcp from a browser.</summary>
public sealed partial class DevelopersPageTests : IAsyncLifetime
{
    private const int PermitPerMinute = 37;

    private readonly ApiFactory _factory = new() { RateLimitPermitPerMinute = PermitPerMinute };

    public ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    // ---- /developers ----

    [Fact]
    public async Task Developers_Get_Returns200WithOneH1AndCanonical()
    {
        var response = await GetAsync("/developers");
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        Html.H1Count(html).ShouldBe(1);
        Html.Canonical(html).ShouldBe("https://eorprovider.com/developers");
        Html.Robots(html).ShouldNotBeNull().ShouldNotContain("noindex");
    }

    [Fact]
    public async Task Developers_Get_HasTitleAndDescription()
    {
        var html = await ReadAsync("/developers");

        html.ShouldContain("<title>API and MCP server for EOR provider data | EOR Provider</title>", Case.Sensitive);
        html.ShouldContain($"<meta name=\"description\" content=\"{DevelopersPageModel.Description}\">", Case.Sensitive);
    }

    [Fact]
    public async Task Developers_Get_ShowsConfiguredRateLimit() =>
        (await ReadAsync("/developers")).ShouldContain($"limited to {PermitPerMinute} requests per minute per IP address", Case.Sensitive);

    [Fact]
    public async Task Developers_Get_ShowsMcpUrlAndClaudeCodeCommand()
    {
        var html = await ReadAsync("/developers");

        html.ShouldContain("<code>https://eorprovider.com/mcp</code>", Case.Sensitive);
        html.ShouldContain("claude mcp add --transport http eorprovider https://eorprovider.com/mcp", Case.Sensitive);
    }

    [Fact]
    public async Task Developers_Get_DocumentsNoSortParameter()
    {
        var html = await ReadAsync("/developers");

        html.ShouldNotContain("<code>sort</code>", Case.Sensitive);
        html.ShouldNotContain("completeness", Case.Insensitive);
        html.ShouldNotContain("<code>sources</code>", Case.Sensitive);
    }

    [Fact]
    public async Task Developers_Get_SaysEditorsSetTheOrder() =>
        (await ReadAsync("/developers")).ShouldContain("in the order set by the EOR Provider editors", Case.Sensitive);

    [Fact]
    public async Task Developers_Get_ListsTheThreeTools()
    {
        var html = await ReadAsync("/developers");

        html.ShouldContain("<code>search_eor_providers</code>", Case.Sensitive);
        html.ShouldContain("<code>get_eor_provider</code>", Case.Sensitive);
        html.ShouldContain("<code>list_eor_countries</code>", Case.Sensitive);
    }

    [Fact]
    public async Task Developers_Get_LinksDiscoveryFiles()
    {
        var html = await ReadAsync("/developers");

        html.ShouldContain("href=\"https://eorprovider.com/mcp/server-card\"", Case.Sensitive);
        html.ShouldContain("href=\"https://eorprovider.com/.well-known/ai-catalog.json\"", Case.Sensitive);
    }

    [Fact]
    public async Task Developers_Get_JsonLdHasWebPage()
    {
        using var jsonLd = Html.JsonLd(await ReadAsync("/developers"));

        Html.Nodes(jsonLd, "WebPage").ShouldHaveSingleItem().GetProperty("url").GetString().ShouldBe("https://eorprovider.com/developers");
    }

    // ---- layout links ----

    [Theory]
    [InlineData("/")]
    [InlineData("/about")]
    [InlineData("/developers")]
    public async Task Layout_AnyPage_LinksDevelopersInHeaderAndFooter(string url)
    {
        var html = await ReadAsync(url);

        HeaderNav().Match(html).Value.ShouldContain("<a class=\"site-nav-link\" href=\"/developers\">API &amp; MCP</a>", Case.Sensitive);
        Footer().Match(html).Value.ShouldContain("<a href=\"/developers\">API &amp; MCP</a>", Case.Sensitive);
    }

    // ---- GET /mcp ----

    [Theory]
    [InlineData("text/html")]
    [InlineData("text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8")]
    public async Task Mcp_GetFromBrowser_RedirectsToDevelopers(string accept)
    {
        var response = await GetMcpAsync(accept);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location?.OriginalString.ShouldBe("/developers");
    }

    [Theory]
    [InlineData("application/json, text/event-stream")]
    [InlineData("text/event-stream")]
    [InlineData(null)]
    public async Task Mcp_GetNotFromBrowser_Returns405AllowPost(string? accept)
    {
        var response = await GetMcpAsync(accept);

        response.StatusCode.ShouldBe(HttpStatusCode.MethodNotAllowed);
        response.Content.Headers.Allow.ShouldBe(["POST"]);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("text/plain");
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("/developers", Case.Sensitive);
    }

    // ---- helpers ----

    private Task<HttpResponseMessage> GetAsync(string url) =>
        _factory.CreateClient().GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);

    private async Task<string> ReadAsync(string url) =>
        await (await GetAsync(url)).Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

    private async Task<HttpResponseMessage> GetMcpAsync(string? accept)
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/mcp", UriKind.Relative));
        if (accept is not null)
        {
            request.Headers.Accept.ParseAdd(accept);
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    [GeneratedRegex("<nav aria-label=\"Main\">.*?</nav>", RegexOptions.Singleline)]
    private static partial Regex HeaderNav();

    [GeneratedRegex("<footer.*?</footer>", RegexOptions.Singleline)]
    private static partial Regex Footer();
}
