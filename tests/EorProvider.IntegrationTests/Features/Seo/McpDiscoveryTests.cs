using System.Net;
using System.Text.Json;

namespace EorProvider.IntegrationTests.Features.Seo;

/// <summary>Agent discovery files: the MCP server card (/mcp/server-card) and the AI catalog (/.well-known/ai-catalog.json).</summary>
public sealed class McpDiscoveryTests : IAsyncLifetime
{
    private const string ServerCard = "/mcp/server-card";
    private const string AiCatalog = "/.well-known/ai-catalog.json";

    private readonly ApiFactory _factory = new();

    public ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Theory]
    [InlineData(ServerCard, "application/mcp-server-card+json")]
    [InlineData(AiCatalog, "application/ai-catalog+json")]
    public async Task Get_DiscoveryFile_Returns200WithMediaType(string url, string mediaType)
    {
        var response = await GetAsync(url);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe(mediaType);
    }

    [Theory]
    [InlineData(ServerCard)]
    [InlineData(AiCatalog)]
    public async Task Get_DiscoveryFile_AllowsAnyOrigin(string url) =>
        (await GetAsync(url)).Headers.GetValues("Access-Control-Allow-Origin").ShouldBe(["*"]);

    [Theory]
    [InlineData(ServerCard)]
    [InlineData(AiCatalog)]
    public async Task Get_DiscoveryFile_IsPubliclyCacheableForAnHour(string url)
    {
        var cache = (await GetAsync(url)).Headers.CacheControl.ShouldNotBeNull();

        cache.Public.ShouldBeTrue();
        cache.MaxAge.ShouldBe(TimeSpan.FromHours(1));
    }

    [Theory]
    [InlineData(ServerCard)]
    [InlineData(AiCatalog)]
    public async Task Get_DiscoveryFileTwice_KeepsCorsAndCacheHeaders(string url)
    {
        // The second response comes from the output cache; it must still carry the headers.
        await GetAsync(url);

        var response = await GetAsync(url);

        response.Headers.GetValues("Access-Control-Allow-Origin").ShouldBe(["*"]);
        response.Headers.CacheControl?.MaxAge.ShouldBe(TimeSpan.FromHours(1));
    }

    [Fact]
    public async Task ServerCard_Get_BodyDescribesRemote()
    {
        using var card = await ReadJsonAsync(ServerCard);
        var root = card.RootElement;

        root.GetProperty("$schema").GetString().ShouldBe("https://static.modelcontextprotocol.io/schemas/v1/server-card.schema.json");
        root.GetProperty("name").GetString().ShouldBe("com.eorprovider/directory");
        root.GetProperty("title").GetString().ShouldBe("EOR Provider");
        root.GetProperty("version").GetString().ShouldBe("1.0.0");
        root.GetProperty("websiteUrl").GetString().ShouldBe("https://eorprovider.com/developers");
        var remote = root.GetProperty("remotes").EnumerateArray().ShouldHaveSingleItem();
        remote.GetProperty("type").GetString().ShouldBe("streamable-http");
        remote.GetProperty("url").GetString().ShouldBe("https://eorprovider.com/mcp");
        remote.GetProperty("supportedProtocolVersions").EnumerateArray().First().GetString().ShouldBe("2026-07-28");
    }

    [Fact]
    public async Task AiCatalog_Get_BodyPointsToServerCard()
    {
        using var catalog = await ReadJsonAsync(AiCatalog);
        var root = catalog.RootElement;

        root.GetProperty("specVersion").GetString().ShouldBe("1.0");
        var entry = root.GetProperty("entries").EnumerateArray().ShouldHaveSingleItem();
        entry.GetProperty("identifier").GetString().ShouldBe("urn:air:eorprovider.com:mcp:directory");
        entry.GetProperty("type").GetString().ShouldBe("application/mcp-server-card+json");
        entry.GetProperty("url").GetString().ShouldBe("https://eorprovider.com/mcp/server-card");
    }

    [Fact]
    public async Task AiCatalog_Get_MediaTypeIsNotEscaped() =>
        (await (await GetAsync(AiCatalog)).Content.ReadAsStringAsync(TestContext.Current.CancellationToken))
            .ShouldContain("\"application/mcp-server-card+json\"", Case.Sensitive);

    [Fact]
    public async Task ServerCard_UrlFromAiCatalog_ServesTheCard()
    {
        using var catalog = await ReadJsonAsync(AiCatalog);
        var url = new Uri(catalog.RootElement.GetProperty("entries")[0].GetProperty("url").GetString()!);

        (await GetAsync(url.PathAndQuery)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private Task<HttpResponseMessage> GetAsync(string url) =>
        _factory.CreateClient().GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);

    private async Task<JsonDocument> ReadJsonAsync(string url) =>
        JsonDocument.Parse(await (await GetAsync(url)).Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
}
