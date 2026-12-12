using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Client;

namespace EorProvider.IntegrationTests.Features.Admin.ProviderCountries;

/// <summary>
/// Admin MCP tools <c>admin_list_countries</c>, <c>admin_set_country</c> and <c>admin_delete_country</c>.
/// Seed: <see cref="SiteSeed"/> (Alpha covers US).
/// </summary>
public sealed class ProviderCountriesToolTests : IAsyncLifetime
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
    public async Task SetCountry_New_ReturnsRowAndListShowsIt()
    {
        var row = Mcp.Structured(await SetAsync(_alphaId, "de"));

        row.GetProperty("countryCode").GetString().ShouldBe("DE");
        row.GetProperty("countryName").GetString().ShouldBe("Germany");
        row.GetProperty("coverage").GetString().ShouldBe("Partner");
        var items = Mcp.Items(await Mcp.CallAsync(_client, "admin_list_countries", new Dictionary<string, object?> { ["providerId"] = _alphaId }));
        items.EnumerateArray().Select(c => c.GetProperty("countryCode").GetString()).ShouldBe(["DE", "US"], ignoreOrder: true);
    }

    [Fact]
    public async Task SetCountry_UnknownCode_ReturnsFieldError() =>
        Mcp.Error(await SetAsync(_alphaId, "ZZ"))
            .ShouldContain("countryCode: Unknown country. Use an ISO 3166-1 alpha-2 code, e.g. DE.", Case.Sensitive);

    [Fact]
    public async Task SetCountry_UnknownProvider_ReturnsNotFoundError() =>
        Mcp.Error(await SetAsync(999999, "DE")).ShouldContain("No provider with id 999999.", Case.Sensitive);

    [Fact]
    public async Task DeleteCountry_Existing_RemovesIt()
    {
        var text = Mcp.Text(await Mcp.CallAsync(_client, "admin_delete_country", new Dictionary<string, object?> { ["providerId"] = _alphaId, ["countryCode"] = "US" }));

        text.ShouldContain($"Deleted country US of provider {_alphaId}.", Case.Sensitive);
        (await _factory.QueryAsync(db => db.ProviderCountries.CountAsync(c => c.ProviderId == _alphaId))).ShouldBe(0);
    }

    [Fact]
    public async Task DeleteCountry_NotCovered_ReturnsNotFoundError() =>
        Mcp.Error(await Mcp.CallAsync(_client, "admin_delete_country", new Dictionary<string, object?> { ["providerId"] = _alphaId, ["countryCode"] = "DE" }))
            .ShouldContain($"Provider {_alphaId} has no country 'DE'", Case.Sensitive);

    private Task<ModelContextProtocol.Protocol.CallToolResult> SetAsync(int providerId, string countryCode) =>
        Mcp.CallAsync(_client, "admin_set_country", new Dictionary<string, object?>
        {
            ["providerId"] = providerId,
            ["countryCode"] = countryCode,
            ["country"] = new Dictionary<string, object?>
            {
                ["coverage"] = "Partner",
                ["sourceUrl"] = "https://alpha.example/countries",
                ["verifiedOn"] = "2026-12-01",
            },
        });
}
