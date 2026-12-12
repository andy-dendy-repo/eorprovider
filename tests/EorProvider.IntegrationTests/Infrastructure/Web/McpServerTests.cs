using System.Net;
using System.Text;
using EorProvider.Api.Infrastructure.Web;
using ModelContextProtocol.Client;

namespace EorProvider.IntegrationTests.Infrastructure.Web;

/// <summary>The MCP server at /mcp (<see cref="McpSetup"/>): handshake and tool list, through the SDK's own client.</summary>
public sealed class McpServerTests : IAsyncLifetime
{
    private static readonly string[] ToolNames = ["search_eor_providers", "get_eor_provider", "list_eor_countries"];

    private readonly ApiFactory _factory = new();

    public ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Post_BodyOverLimit_Returns413()
    {
        var padding = new string('x', McpSetup.MaxRequestBytes);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/mcp", UriKind.Relative))
        {
            Content = new StringContent(
                """{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"search_eor_providers","arguments":{"text":""" + "\"" + padding + "\"}}}",
                Encoding.UTF8,
                "application/json"),
        };
        request.Headers.Accept.ParseAdd("application/json, text/event-stream");

        using var response = await _factory.CreateClient().SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
    }

    [Fact]
    public async Task Initialize_Connect_ServerInfoHasRegistryNameTitleAndWebsite()
    {
        await using var client = await Mcp.ConnectAsync(_factory);

        client.ServerInfo.ShouldNotBeNull().Name.ShouldBe("com.eorprovider/directory");
        client.ServerInfo.Title.ShouldBe("EOR Provider");
        client.ServerInfo.Version.ShouldBe(McpSetup.Version);
        client.ServerInfo.WebsiteUrl.ShouldBe("https://eorprovider.com/developers");
    }

    [Fact]
    public async Task Initialize_Connect_SendsInstructions()
    {
        await using var client = await Mcp.ConnectAsync(_factory);

        client.ServerInstructions.ShouldBe(McpSetup.Instructions);
    }

    public static TheoryData<string> AdvertisedProtocolVersions() => [.. McpSetup.ProtocolVersions];

    [Theory]
    [MemberData(nameof(AdvertisedProtocolVersions))]
    public async Task Initialize_AdvertisedProtocolVersion_IsNegotiated(string version)
    {
        // The server card lists McpSetup.ProtocolVersions by hand; each one must really be accepted by the SDK.
        await using var client = await Mcp.ConnectAsync(_factory, protocolVersion: version);

        client.NegotiatedProtocolVersion.ShouldBe(version);
    }

    [Fact]
    public async Task ListTools_Always_ReturnsExactlyTheThreeTools()
    {
        await using var client = await Mcp.ConnectAsync(_factory);

        var tools = await client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);

        tools.Select(t => t.Name).ShouldBe(ToolNames, ignoreOrder: true);
    }

    [Theory]
    [InlineData("admin_list_providers")]
    [InlineData("admin_get_provider")]
    [InlineData("admin_update_provider")]
    public async Task CallTool_AdminToolOnPublicServer_IsRejected(string name)
    {
        await using var client = await Mcp.ConnectAsync(_factory);

        await Should.ThrowAsync<ModelContextProtocol.McpException>(async () =>
            await client.CallToolAsync(name, new Dictionary<string, object?> { ["providerId"] = 1 }, cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ListTools_Public_HasNoAdminTools()
    {
        await using var client = await Mcp.ConnectAsync(_factory);

        var tools = await client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);

        tools.Select(t => t.Name).ShouldNotContain(name => name.StartsWith("admin_", StringComparison.Ordinal));
    }

    public static TheoryData<string> Tools() => [.. ToolNames];

    [Theory]
    [MemberData(nameof(Tools))]
    public async Task ListTools_Tool_IsReadOnlyIdempotentNonDestructiveClosedWorld(string name)
    {
        var tool = await FindToolAsync(name);

        var annotations = tool.ProtocolTool.Annotations.ShouldNotBeNull();
        annotations.ReadOnlyHint.ShouldBe(true);
        annotations.IdempotentHint.ShouldBe(true);
        annotations.DestructiveHint.ShouldBe(false);
        annotations.OpenWorldHint.ShouldBe(false);
    }

    [Theory]
    [MemberData(nameof(Tools))]
    public async Task ListTools_Tool_HasTitleDescriptionAndOutputSchema(string name)
    {
        var tool = await FindToolAsync(name);

        tool.Title.ShouldNotBeNullOrWhiteSpace();
        tool.Description.ShouldNotBeNullOrWhiteSpace();
        tool.ProtocolTool.OutputSchema.ShouldNotBeNull();
    }

    [Fact]
    public async Task ListTools_Search_InputSchemaHasTypedFilters()
    {
        var tool = await FindToolAsync("search_eor_providers");

        var properties = tool.JsonSchema.GetProperty("properties");
        foreach (var parameter in new[] { "text", "countries", "ownedEntity", "services", "entityModels", "minPrice", "maxPrice", "hasPrice", "minCountries", "page", "pageSize" })
        {
            properties.TryGetProperty(parameter, out _).ShouldBeTrue($"missing parameter {parameter}");
        }

        properties.GetProperty("services").GetProperty("description").GetString().ShouldNotBeNull()
            .ShouldContain("employer-of-record, contractor-of-record, contractor-management, global-payroll, peo, visa-immigration, benefits-administration, background-checks, equipment, relocation, hris, compliance", Case.Sensitive);
    }

    [Theory]
    [InlineData("sort")]
    [InlineData("sortOrder")]
    public async Task ListTools_Search_HasNoSortParameter(string parameter)
    {
        var tool = await FindToolAsync("search_eor_providers");

        tool.JsonSchema.GetProperty("properties").TryGetProperty(parameter, out _).ShouldBeFalse();
    }

    [Fact]
    public async Task ListTools_Search_DescriptionSaysEditorsSetTheOrder()
    {
        var tool = await FindToolAsync("search_eor_providers");

        tool.Description.ShouldContain("in the order set by the EOR Provider editors", Case.Sensitive);
    }

    [Fact]
    public async Task ListTools_GetProvider_SlugIsRequired()
    {
        var tool = await FindToolAsync("get_eor_provider");

        tool.JsonSchema.GetProperty("required").EnumerateArray().Select(e => e.GetString()).ShouldBe(["slug"]);
    }

    private async Task<McpClientTool> FindToolAsync(string name)
    {
        await using var client = await Mcp.ConnectAsync(_factory);
        var tools = await client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);
        return tools.Where(t => t.Name == name).ShouldHaveSingleItem();
    }
}
