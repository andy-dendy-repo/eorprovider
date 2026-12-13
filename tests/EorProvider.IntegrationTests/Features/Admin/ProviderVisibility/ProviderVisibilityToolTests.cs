using System.Net;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Client;

namespace EorProvider.IntegrationTests.Features.Admin.ProviderVisibility;

/// <summary>Admin MCP tool <c>admin_set_provider_visibility</c>. Seed: <see cref="SiteSeed"/>.</summary>
public sealed class ProviderVisibilityToolTests : IAsyncLifetime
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
    public async Task SetVisibility_False_HidesProviderPublicly()
    {
        var body = Mcp.Structured(await SetAsync(_alphaId, isVisible: false));

        body.GetProperty("id").GetInt32().ShouldBe(_alphaId);
        body.GetProperty("isVisible").GetBoolean().ShouldBeFalse();
        (await IsVisibleAsync()).ShouldBeFalse();
        var response = await _factory.CreateClient().GetAsync(new Uri("/providers/alpha-eor", UriKind.Relative), TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task SetVisibility_TrueAfterHidden_ShowsProviderAgain()
    {
        Mcp.Structured(await SetAsync(_alphaId, isVisible: false));

        var body = Mcp.Structured(await SetAsync(_alphaId, isVisible: true));

        body.GetProperty("isVisible").GetBoolean().ShouldBeTrue();
        (await IsVisibleAsync()).ShouldBeTrue();
    }

    [Fact]
    public async Task SetVisibility_HiddenProvider_StillReadableByAdminTools()
    {
        Mcp.Structured(await SetAsync(_alphaId, isVisible: false));

        var body = Mcp.Structured(await Mcp.CallAsync(_client, "admin_get_provider", new Dictionary<string, object?> { ["providerId"] = _alphaId }));

        body.GetProperty("isVisible").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task SetVisibility_Unknown_ReturnsNotFoundError() =>
        Mcp.Error(await SetAsync(999999, isVisible: false)).ShouldContain("No provider with id 999999.", Case.Sensitive);

    private Task<ModelContextProtocol.Protocol.CallToolResult> SetAsync(int providerId, bool isVisible) =>
        Mcp.CallAsync(_client, "admin_set_provider_visibility", new Dictionary<string, object?> { ["providerId"] = providerId, ["isVisible"] = isVisible });

    private Task<bool> IsVisibleAsync() =>
        _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().Where(p => p.Id == _alphaId).Select(p => p.IsVisible).SingleAsync());
}
