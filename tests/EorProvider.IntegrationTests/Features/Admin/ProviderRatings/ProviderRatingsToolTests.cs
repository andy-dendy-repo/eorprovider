using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Client;

namespace EorProvider.IntegrationTests.Features.Admin.ProviderRatings;

/// <summary>
/// Admin MCP tools <c>admin_list_ratings</c>, <c>admin_set_rating</c> and <c>admin_delete_rating</c>.
/// Seed: <see cref="SiteSeed"/> (Alpha has no ratings).
/// </summary>
public sealed class ProviderRatingsToolTests : IAsyncLifetime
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
    public async Task SetRating_New_ReturnsRowAndListShowsIt()
    {
        var row = Mcp.Structured(await SetAsync(_alphaId, "G2", score: 4.6m));

        row.GetProperty("platform").GetString().ShouldBe("G2");
        row.GetProperty("score").GetDecimal().ShouldBe(4.6m);
        row.GetProperty("reviewCount").GetInt32().ShouldBe(120);
        var items = Mcp.Items(await Mcp.CallAsync(_client, "admin_list_ratings", new Dictionary<string, object?> { ["providerId"] = _alphaId }));
        items.EnumerateArray().ShouldHaveSingleItem().GetProperty("platform").GetString().ShouldBe("G2");
    }

    [Fact]
    public async Task SetRating_ScoreAboveScale_ReturnsScoreErrorAndSavesNothing()
    {
        var error = Mcp.Error(await SetAsync(_alphaId, "G2", score: 6m));

        error.ShouldContain("score: Must be between 0 and the scale.", Case.Sensitive);
        (await _factory.QueryAsync(db => db.ProviderRatings.CountAsync(r => r.ProviderId == _alphaId))).ShouldBe(0);
    }

    [Fact]
    public async Task SetRating_UnknownProvider_ReturnsNotFoundError() =>
        Mcp.Error(await SetAsync(999999, "G2", score: 4m)).ShouldContain("No provider with id 999999.", Case.Sensitive);

    [Fact]
    public async Task DeleteRating_Existing_RemovesIt()
    {
        Mcp.Structured(await SetAsync(_alphaId, "Trustpilot", score: 4m));

        var text = Mcp.Text(await Mcp.CallAsync(_client, "admin_delete_rating", new Dictionary<string, object?> { ["providerId"] = _alphaId, ["platform"] = "Trustpilot" }));

        text.ShouldContain($"Deleted rating Trustpilot of provider {_alphaId}.", Case.Sensitive);
        (await _factory.QueryAsync(db => db.ProviderRatings.CountAsync(r => r.ProviderId == _alphaId))).ShouldBe(0);
    }

    [Fact]
    public async Task DeleteRating_NotStored_ReturnsNotFoundError() =>
        Mcp.Error(await Mcp.CallAsync(_client, "admin_delete_rating", new Dictionary<string, object?> { ["providerId"] = _alphaId, ["platform"] = "G2" }))
            .ShouldContain($"Provider {_alphaId} has no 'G2' rating", Case.Sensitive);

    private Task<ModelContextProtocol.Protocol.CallToolResult> SetAsync(int providerId, string platform, decimal score) =>
        Mcp.CallAsync(_client, "admin_set_rating", new Dictionary<string, object?>
        {
            ["providerId"] = providerId,
            ["platform"] = platform,
            ["rating"] = new Dictionary<string, object?>
            {
                ["score"] = score,
                ["scale"] = 5,
                ["reviewCount"] = 120,
                ["sourceUrl"] = "https://g2.example/alpha",
                ["verifiedOn"] = "2026-12-01",
            },
        });
}
