using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Client;

namespace EorProvider.IntegrationTests.Features.Admin.ListProviders;

/// <summary>Admin MCP tool <c>admin_list_providers</c>. Seed: <see cref="SiteSeed"/>.</summary>
public sealed class AdminListProvidersToolTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { ImportApiKey = AdminClient.Key };
    private McpClient _client = null!;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        _client = await Mcp.ConnectAdminAsync(_factory);
    }

    public async ValueTask DisposeAsync()
    {
        await _client.DisposeAsync();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task ListProviders_NoSearch_ReturnsAllIncludingHidden()
    {
        await _factory.QueryAsync(db => db.Providers.Where(p => p.Slug == "beta-eor").ExecuteUpdateAsync(s => s.SetProperty(p => p.IsVisible, false)));

        var body = Mcp.Structured(await Mcp.CallAsync(_client, "admin_list_providers"));

        body.GetProperty("total").GetInt32().ShouldBe(4);
        body.GetProperty("items").EnumerateArray().Select(p => p.GetProperty("name").GetString()).ShouldContain("Beta EOR");
    }

    [Fact]
    public async Task ListProviders_Search_FiltersByName()
    {
        var body = Mcp.Structured(await Mcp.CallAsync(_client, "admin_list_providers", new Dictionary<string, object?> { ["search"] = "alpha" }));

        body.GetProperty("items").EnumerateArray().ShouldHaveSingleItem().GetProperty("slug").GetString().ShouldBe("alpha-eor");
    }
}
