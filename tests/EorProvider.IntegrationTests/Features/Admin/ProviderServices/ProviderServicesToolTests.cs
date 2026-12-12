using ModelContextProtocol.Client;

namespace EorProvider.IntegrationTests.Features.Admin.ProviderServices;

/// <summary>Admin MCP tools <c>admin_get_services</c> and <c>admin_set_services</c>. Seed: <see cref="SiteSeed"/> (Alpha offers EOR).</summary>
public sealed class ProviderServicesToolTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { ImportApiKey = AdminClient.Key };
    private McpClient _client = null!;
    private int _alphaId;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        _alphaId = await AdminApiClient.IdAsync(_factory, "alpha-eor");
        _client = await Mcp.ConnectAdminAsync(_factory);
    }

    public async ValueTask DisposeAsync()
    {
        await _client.DisposeAsync();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task GetServices_Existing_ReturnsSlugs() =>
        Services(Mcp.Structured(await Mcp.CallAsync(_client, "admin_get_services", new Dictionary<string, object?> { ["providerId"] = _alphaId })))
            .ShouldBe(["employer-of-record"]);

    [Fact]
    public async Task SetServices_List_ReplacesTheSetInDisplayOrder()
    {
        Mcp.Structured(await SetAsync(_alphaId, "global-payroll", "employer-of-record"));

        Services(Mcp.Structured(await Mcp.CallAsync(_client, "admin_get_services", new Dictionary<string, object?> { ["providerId"] = _alphaId })))
            .ShouldBe(["employer-of-record", "global-payroll"]);
    }

    [Fact]
    public async Task SetServices_UnknownSlug_ReturnsServicesError() =>
        Mcp.Error(await SetAsync(_alphaId, "made-up")).ShouldContain("services[0]: Use one of: employer-of-record,", Case.Sensitive);

    [Fact]
    public async Task SetServices_UnknownProvider_ReturnsNotFoundError() =>
        Mcp.Error(await SetAsync(999999, "employer-of-record")).ShouldContain("No provider with id 999999.", Case.Sensitive);

    private Task<ModelContextProtocol.Protocol.CallToolResult> SetAsync(int providerId, params string[] services) =>
        Mcp.CallAsync(_client, "admin_set_services", new Dictionary<string, object?> { ["providerId"] = providerId, ["services"] = services });

    private static List<string?> Services(System.Text.Json.JsonElement body) =>
        body.GetProperty("services").EnumerateArray().Select(s => s.GetString()).ToList();
}
