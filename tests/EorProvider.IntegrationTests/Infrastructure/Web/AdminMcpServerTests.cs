using System.Net;
using System.Net.Http.Headers;
using System.Text;
using EorProvider.Api.Infrastructure.Web;
using EorProvider.IntegrationTests.Features.Admin;

namespace EorProvider.IntegrationTests.Infrastructure.Web;

/// <summary>
/// The admin MCP server at <c>/api/admin/mcp</c> (<see cref="McpSetup.AdminPath"/>): access-key guard (X-Import-Key or
/// Bearer), the admin tool set kept apart from the public one, admin server info, size cap, and that no public surface lists it.
/// </summary>
public sealed class AdminMcpServerTests : IAsyncLifetime
{
    private const string AdminMcp = "/api/admin/mcp";

    private static readonly string[] AdminToolNames =
    [
        "admin_list_providers", "admin_get_provider", "admin_create_provider", "admin_update_provider", "admin_delete_provider",
        "admin_set_provider_visibility", "admin_get_services", "admin_set_services",
        "admin_list_prices", "admin_add_price", "admin_update_price", "admin_delete_price",
        "admin_list_countries", "admin_set_country", "admin_delete_country",
        "admin_list_terms", "admin_set_term", "admin_delete_term",
        "admin_list_ratings", "admin_set_rating", "admin_delete_rating",
        "admin_list_aliases", "admin_add_alias", "admin_delete_alias",
    ];

    private static readonly string[] ReadOnlyToolNames =
    [
        "admin_list_providers", "admin_get_provider", "admin_get_services", "admin_list_prices", "admin_list_countries",
        "admin_list_terms", "admin_list_ratings", "admin_list_aliases",
    ];

    private readonly ApiFactory _factory = new() { ImportApiKey = AdminClient.Key };

    public ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    // ---- access key ----

    [Fact]
    public async Task Post_NoKeyConfigured_Returns404()
    {
        await using var closed = new ApiFactory();

        using var response = await PostInitializeAsync(closed, request => request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", AdminClient.Key));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Post_NoKey_Returns401NoStore()
    {
        using var response = await PostInitializeAsync(_factory, _ => { });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.CacheControl?.NoStore.ShouldBe(true);
    }

    public static TheoryData<string, string> WrongKeys() => new()
    {
        { ImportKeyFilter.Header, "wrong-key" },
        { "Authorization", "Bearer wrong-key" },
        { "Authorization", "Bearer " + AdminClient.Key.ToUpperInvariant() },
        { "Authorization", "Basic " + AdminClient.Key },
        { "Authorization", AdminClient.Key },
        { "X-Api-Key", AdminClient.Key },
    };

    [Theory]
    [MemberData(nameof(WrongKeys))]
    public async Task Post_WrongKey_Returns401(string header, string value)
    {
        using var response = await PostInitializeAsync(_factory, request => request.Headers.TryAddWithoutValidation(header, value));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    public static TheoryData<string, string> RightKeys() => new()
    {
        { ImportKeyFilter.Header, AdminClient.Key },
        { "Authorization", "Bearer " + AdminClient.Key },
        { "Authorization", "bearer " + AdminClient.Key },
    };

    [Theory]
    [MemberData(nameof(RightKeys))]
    public async Task Post_RightKey_Returns200(string header, string value)
    {
        using var response = await PostInitializeAsync(_factory, request => request.Headers.TryAddWithoutValidation(header, value));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Post_ImportKeyRightAndBearerWrong_UsesImportKeyAndReturns200()
    {
        using var response = await PostInitializeAsync(_factory, request =>
        {
            request.Headers.Add(ImportKeyFilter.Header, AdminClient.Key);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "wrong-key");
        });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Post_ManyRequests_IsNotRateLimited()
    {
        // This factory allows 1 public API request per minute; the admin server has no rate limit.
        await using var strict = new ApiFactory { ImportApiKey = AdminClient.Key, RateLimitPermitPerMinute = 1 };
        for (var i = 0; i < 3; i++)
        {
            using var response = await PostInitializeAsync(strict, request => request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", AdminClient.Key));
            response.StatusCode.ShouldBe(HttpStatusCode.OK, $"request {i + 1}");
        }
    }

    [Fact]
    public async Task Connect_XImportKeyHeader_ListsAdminTools()
    {
        await using var client = await Mcp.ConnectAdminAsync(_factory, http => http.DefaultRequestHeaders.Add(ImportKeyFilter.Header, AdminClient.Key));

        var tools = await client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);

        tools.Count.ShouldBe(AdminToolNames.Length);
    }

    [Fact]
    public async Task Post_BodyOverLimitWithKey_Returns413()
    {
        var padding = new string('x', McpSetup.MaxRequestBytes);
        var body = """{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"admin_list_providers","arguments":{"search":""" + "\"" + padding + "\"}}}";

        using var response = await PostAsync(_factory, body, request => request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", AdminClient.Key));

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
    }

    // ---- tool sets ----

    [Fact]
    public async Task ListTools_Admin_ReturnsExactlyTheAdminTools()
    {
        await using var client = await Mcp.ConnectAdminAsync(_factory);

        var tools = await client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);

        tools.Select(t => t.Name).ShouldBe(AdminToolNames, ignoreOrder: true);
    }

    [Fact]
    public async Task ListTools_Admin_EveryToolHasTitleDescriptionAndAnnotations()
    {
        await using var client = await Mcp.ConnectAdminAsync(_factory);

        var tools = await client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);

        tools.Where(t => string.IsNullOrWhiteSpace(t.Title) || string.IsNullOrWhiteSpace(t.Description) || t.ProtocolTool.Annotations is null)
            .Select(t => t.Name)
            .ShouldBeEmpty();
    }

    [Fact]
    public async Task ListTools_Admin_ReadToolsAreReadOnlyAndWriteToolsAreNot()
    {
        await using var client = await Mcp.ConnectAdminAsync(_factory);

        var tools = await client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);

        tools.Where(t => t.ProtocolTool.Annotations!.ReadOnlyHint == true).Select(t => t.Name).ShouldBe(ReadOnlyToolNames, ignoreOrder: true);
    }

    [Theory]
    [InlineData("admin_delete_provider")]
    [InlineData("admin_update_provider")]
    [InlineData("admin_delete_price")]
    public async Task ListTools_Admin_DestructiveToolIsMarkedDestructive(string name)
    {
        await using var client = await Mcp.ConnectAdminAsync(_factory);

        var tools = await client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);

        tools.Single(t => t.Name == name).ProtocolTool.Annotations!.DestructiveHint.ShouldBe(true);
    }

    [Fact]
    public async Task ListTools_PublicAfterAdmin_StillOnlyPublicTools()
    {
        // The tool set is picked per request; an admin request must not leak its tools into later public requests.
        await using (var admin = await Mcp.ConnectAdminAsync(_factory))
        {
            (await admin.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken)).Count.ShouldBe(AdminToolNames.Length);
        }

        await using var client = await Mcp.ConnectAsync(_factory, clientIp: "203.0.113.10");
        var tools = await client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);

        tools.Select(t => t.Name).ShouldBe(["search_eor_providers", "get_eor_provider", "list_eor_countries"], ignoreOrder: true);
    }

    [Fact]
    public async Task CallTool_PublicToolOnAdminServer_IsRejected()
    {
        await using var client = await Mcp.ConnectAdminAsync(_factory);

        await Should.ThrowAsync<ModelContextProtocol.McpException>(async () =>
            await client.CallToolAsync("search_eor_providers", cancellationToken: TestContext.Current.CancellationToken));
    }

    // ---- server info ----

    [Fact]
    public async Task Initialize_Admin_ReturnsAdminServerInfo()
    {
        await using var client = await Mcp.ConnectAdminAsync(_factory);

        var info = client.ServerInfo.ShouldNotBeNull();
        info.Name.ShouldBe("com.eorprovider/admin");
        info.Title.ShouldBe("EOR Provider admin");
        info.Version.ShouldBe(McpSetup.Version);
    }

    [Fact]
    public async Task Initialize_Admin_SendsAdminInstructions()
    {
        await using var client = await Mcp.ConnectAdminAsync(_factory);

        client.ServerInstructions.ShouldBe(McpSetup.AdminInstructions);
    }

    [Fact]
    public async Task Initialize_PublicAfterAdmin_KeepsPublicServerInfoAndInstructions()
    {
        await using (await Mcp.ConnectAdminAsync(_factory))
        {
        }

        await using var client = await Mcp.ConnectAsync(_factory, clientIp: "203.0.113.11");

        client.ServerInfo.ShouldNotBeNull().Name.ShouldBe("com.eorprovider/directory");
        client.ServerInstructions.ShouldBe(McpSetup.Instructions);
    }

    // ---- not listed publicly ----

    [Theory]
    [InlineData("/mcp/server-card")]
    [InlineData("/.well-known/ai-catalog.json")]
    [InlineData("/developers")]
    [InlineData("/llms.txt")]
    public async Task Get_PublicSurface_DoesNotMentionAdminMcp(string url)
    {
        await using var factory = new ApiFactory { ImportApiKey = AdminClient.Key };
        var response = await factory.CreateClient().GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        body.ShouldNotContain("/api/admin");
        body.ShouldNotContain("admin_");
        body.ShouldContain("/mcp"); // control: the page does describe the public server
    }

    private static Task<HttpResponseMessage> PostInitializeAsync(ApiFactory factory, Action<HttpRequestMessage> authorize) =>
        PostAsync(
            factory,
            """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"tests","version":"1.0"}}}""",
            authorize);

    private static async Task<HttpResponseMessage> PostAsync(ApiFactory factory, string body, Action<HttpRequestMessage> authorize)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(AdminMcp, UriKind.Relative))
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        request.Headers.Accept.ParseAdd("application/json, text/event-stream");
        authorize(request);
        return await factory.CreateClient().SendAsync(request, TestContext.Current.CancellationToken);
    }
}
