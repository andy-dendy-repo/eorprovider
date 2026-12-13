using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Client;

namespace EorProvider.IntegrationTests.Features.Admin.ProviderAliases;

/// <summary>
/// Admin MCP tools <c>admin_list_aliases</c>, <c>admin_add_alias</c> and <c>admin_delete_alias</c>.
/// Seed: <see cref="SiteSeed"/> (Alpha has the alias "alpha global").
/// </summary>
public sealed class ProviderAliasesToolTests : IAsyncLifetime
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
    public async Task AddAlias_New_ReturnsLowerCaseRowAndListShowsIt()
    {
        var row = Mcp.Structured(await AddAsync(_alphaId, "Alpha Technologies"));

        row.GetProperty("alias").GetString().ShouldBe("alpha technologies");
        var items = Mcp.Items(await Mcp.CallAsync(_client, "admin_list_aliases", new Dictionary<string, object?> { ["providerId"] = _alphaId }));
        items.EnumerateArray().Select(a => a.GetProperty("alias").GetString()).ShouldBe(["alpha global", "alpha technologies"], ignoreOrder: true);
    }

    [Fact]
    public async Task AddAlias_Duplicate_ReturnsAliasError() =>
        Mcp.Error(await AddAsync(_alphaId, "Alpha Global")).ShouldContain("alias: This provider already has this alias.", Case.Sensitive);

    [Fact]
    public async Task AddAlias_Empty_ReturnsAliasError() =>
        Mcp.Error(await AddAsync(_alphaId, "  ")).ShouldContain("alias: Required.", Case.Sensitive);

    [Fact]
    public async Task AddAlias_UnknownProvider_ReturnsNotFoundError() =>
        Mcp.Error(await AddAsync(999999, "Zeta")).ShouldContain("No provider with id 999999.", Case.Sensitive);

    [Fact]
    public async Task DeleteAlias_Existing_RemovesIt()
    {
        var aliasId = await _factory.QueryAsync(db => db.ProviderAliases.Where(a => a.ProviderId == _alphaId).Select(a => a.Id).SingleAsync());

        var text = Mcp.Text(await Mcp.CallAsync(_client, "admin_delete_alias", new Dictionary<string, object?> { ["providerId"] = _alphaId, ["aliasId"] = aliasId }));

        text.ShouldContain($"Deleted alias {aliasId} of provider {_alphaId}.", Case.Sensitive);
        (await _factory.QueryAsync(db => db.ProviderAliases.CountAsync(a => a.ProviderId == _alphaId))).ShouldBe(0);
    }

    [Fact]
    public async Task DeleteAlias_Unknown_ReturnsNotFoundError() =>
        Mcp.Error(await Mcp.CallAsync(_client, "admin_delete_alias", new Dictionary<string, object?> { ["providerId"] = _alphaId, ["aliasId"] = 999999 }))
            .ShouldContain($"No alias 999999 on provider {_alphaId}.", Case.Sensitive);

    private Task<ModelContextProtocol.Protocol.CallToolResult> AddAsync(int providerId, string alias) =>
        Mcp.CallAsync(_client, "admin_add_alias", new Dictionary<string, object?> { ["providerId"] = providerId, ["alias"] = alias });
}
