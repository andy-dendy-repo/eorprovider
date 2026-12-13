using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Client;

namespace EorProvider.IntegrationTests.Features.Admin.DeleteProvider;

/// <summary>Admin MCP tool <c>admin_delete_provider</c>. Seed: <see cref="SiteSeed"/>.</summary>
public sealed class DeleteProviderToolTests : IAsyncLifetime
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
    public async Task DeleteProvider_Existing_RemovesItAndReturnsName()
    {
        var alphaId = await AdminApiClient.IdAsync(_factory, "alpha-eor");

        var body = Mcp.Structured(await Mcp.CallAsync(_client, "admin_delete_provider", new Dictionary<string, object?> { ["providerId"] = alphaId }));

        body.GetProperty("name").GetString().ShouldBe("Alpha EOR");
        (await _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().AnyAsync(p => p.Id == alphaId))).ShouldBeFalse();
    }

    [Fact]
    public async Task DeleteProvider_Unknown_ReturnsNotFoundError() =>
        Mcp.Error(await Mcp.CallAsync(_client, "admin_delete_provider", new Dictionary<string, object?> { ["providerId"] = 999999 }))
            .ShouldContain("No provider with id 999999.", Case.Sensitive);
}
