using EorProvider.Api.Domain;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Client;

namespace EorProvider.IntegrationTests.Features.Admin.ProviderTerms;

/// <summary>
/// Admin MCP tools <c>admin_list_terms</c>, <c>admin_set_term</c> and <c>admin_delete_term</c>.
/// Seed: <see cref="SiteSeed"/> (Alpha has a charged deposit).
/// </summary>
public sealed class ProviderTermsToolTests : IAsyncLifetime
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
    public async Task SetTerm_Existing_ReplacesItAndListShowsIt()
    {
        var row = Mcp.Structured(await SetAsync(_alphaId, "Deposit", "None"));

        row.GetProperty("kind").GetString().ShouldBe("Deposit");
        row.GetProperty("status").GetString().ShouldBe("None");
        var items = Mcp.Items(await Mcp.CallAsync(_client, "admin_list_terms", new Dictionary<string, object?> { ["providerId"] = _alphaId }));
        items.EnumerateArray().ShouldHaveSingleItem().GetProperty("text").GetString().ShouldBe("No deposit.");
    }

    [Fact]
    public async Task SetTerm_NewKind_AddsIt()
    {
        Mcp.Structured(await SetAsync(_alphaId, "SetupFee", "None"));

        (await _factory.QueryAsync(db => db.ProviderTerms.Where(t => t.ProviderId == _alphaId).Select(t => t.Kind).ToListAsync()))
            .ShouldBe([TermKind.Deposit, TermKind.SetupFee], ignoreOrder: true);
    }

    [Fact]
    public async Task SetTerm_UnknownKind_ReturnsKindError() =>
        Mcp.Error(await SetAsync(_alphaId, "Bonus", "None")).ShouldContain("kind: Use one of: Deposit, SetupFee,", Case.Sensitive);

    [Fact]
    public async Task SetTerm_UnknownProvider_ReturnsNotFoundError() =>
        Mcp.Error(await SetAsync(999999, "Deposit", "None")).ShouldContain("No provider with id 999999.", Case.Sensitive);

    [Fact]
    public async Task DeleteTerm_Existing_RemovesIt()
    {
        var text = Mcp.Text(await Mcp.CallAsync(_client, "admin_delete_term", new Dictionary<string, object?> { ["providerId"] = _alphaId, ["kind"] = "Deposit" }));

        text.ShouldContain($"Deleted term Deposit of provider {_alphaId}.", Case.Sensitive);
        (await _factory.QueryAsync(db => db.ProviderTerms.CountAsync(t => t.ProviderId == _alphaId))).ShouldBe(0);
    }

    private Task<ModelContextProtocol.Protocol.CallToolResult> SetAsync(int providerId, string kind, string status) =>
        Mcp.CallAsync(_client, "admin_set_term", new Dictionary<string, object?>
        {
            ["providerId"] = providerId,
            ["kind"] = kind,
            ["term"] = new Dictionary<string, object?>
            {
                ["status"] = status,
                ["text"] = "No deposit.",
                ["sourceUrl"] = "https://alpha.example/terms",
                ["verifiedOn"] = "2026-12-01",
            },
        });
}
