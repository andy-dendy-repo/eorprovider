using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Client;

namespace EorProvider.IntegrationTests.Features.Admin.ProviderPrices;

/// <summary>
/// Admin MCP tools <c>admin_list_prices</c>, <c>admin_add_price</c>, <c>admin_update_price</c> and <c>admin_delete_price</c>.
/// Seed: <see cref="SiteSeed"/> (Alpha has one global EOR price).
/// </summary>
public sealed class ProviderPricesToolTests : IAsyncLifetime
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
    public async Task ListPrices_Existing_ReturnsStoredPrices()
    {
        var items = Mcp.Items(await Mcp.CallAsync(_client, "admin_list_prices", Args(_alphaId)));

        var price = items.EnumerateArray().ShouldHaveSingleItem();
        price.GetProperty("service").GetString().ShouldBe("Eor");
        price.GetProperty("amountMinor").GetInt64().ShouldBe(39900);
    }

    [Fact]
    public async Task AddPrice_Valid_ReturnsRowAndListShowsIt()
    {
        var added = Mcp.Structured(await Mcp.CallAsync(_client, "admin_add_price", Args(_alphaId, ("price", Price()))));

        added.GetProperty("service").GetString().ShouldBe("Peo");
        added.GetProperty("countryCode").GetString().ShouldBe("DE");
        added.GetProperty("verifiedOn").GetString().ShouldBe("2026-12-01");
        var items = Mcp.Items(await Mcp.CallAsync(_client, "admin_list_prices", Args(_alphaId)));
        items.EnumerateArray().Select(p => p.GetProperty("id").GetInt32()).ShouldContain(added.GetProperty("id").GetInt32());
    }

    [Fact]
    public async Task AddPrice_InvalidService_ReturnsFieldErrorAndSavesNothing()
    {
        var price = Price();
        price["service"] = "Payroll";

        var error = Mcp.Error(await Mcp.CallAsync(_client, "admin_add_price", Args(_alphaId, ("price", price))));

        error.ShouldContain("service: Use one of: Eor, ContractorOfRecord, ContractorManagement, GlobalPayroll, Peo.", Case.Sensitive);
        (await _factory.QueryAsync(db => db.ProviderPrices.CountAsync(p => p.ProviderId == _alphaId))).ShouldBe(1);
    }

    [Fact]
    public async Task AddPrice_UnknownProvider_ReturnsNotFoundError() =>
        Mcp.Error(await Mcp.CallAsync(_client, "admin_add_price", Args(999999, ("price", Price()))))
            .ShouldContain("No provider with id 999999.", Case.Sensitive);

    [Fact]
    public async Task UpdatePrice_Existing_ReplacesAmount()
    {
        var priceId = await AlphaPriceIdAsync();
        var price = Price(country: null, service: "Eor");
        price["amountMinor"] = 45000;
        price["amountUsdMinor"] = 45000;

        var updated = Mcp.Structured(await Mcp.CallAsync(_client, "admin_update_price", Args(_alphaId, ("priceId", priceId), ("price", price))));

        updated.GetProperty("amountMinor").GetInt64().ShouldBe(45000);
        (await _factory.QueryAsync(db => db.ProviderPrices.Where(p => p.Id == priceId).Select(p => p.AmountMinor).SingleAsync())).ShouldBe(45000);
    }

    [Fact]
    public async Task UpdatePrice_UnknownPrice_ReturnsNotFoundError() =>
        Mcp.Error(await Mcp.CallAsync(_client, "admin_update_price", Args(_alphaId, ("priceId", 999999), ("price", Price()))))
            .ShouldContain($"No price 999999 on provider {_alphaId}.", Case.Sensitive);

    [Fact]
    public async Task DeletePrice_Existing_RemovesIt()
    {
        var priceId = await AlphaPriceIdAsync();

        var text = Mcp.Text(await Mcp.CallAsync(_client, "admin_delete_price", Args(_alphaId, ("priceId", priceId))));

        text.ShouldContain($"Deleted price {priceId} of provider {_alphaId}.", Case.Sensitive);
        (await _factory.QueryAsync(db => db.ProviderPrices.CountAsync(p => p.ProviderId == _alphaId))).ShouldBe(0);
    }

    [Fact]
    public async Task DeletePrice_Unknown_ReturnsNotFoundError() =>
        Mcp.Error(await Mcp.CallAsync(_client, "admin_delete_price", Args(_alphaId, ("priceId", 999999))))
            .ShouldContain("No price 999999", Case.Sensitive);

    private Task<int> AlphaPriceIdAsync() =>
        _factory.QueryAsync(db => db.ProviderPrices.Where(p => p.ProviderId == _alphaId).Select(p => p.Id).SingleAsync());

    private static Dictionary<string, object?> Args(int providerId, params (string Name, object? Value)[] more)
    {
        var args = new Dictionary<string, object?> { ["providerId"] = providerId };
        foreach (var (name, value) in more)
        {
            args[name] = value;
        }

        return args;
    }

    private static Dictionary<string, object?> Price(string? country = "DE", string service = "Peo") => new()
    {
        ["service"] = service,
        ["countryCode"] = country,
        ["status"] = "Published",
        ["amountMinor"] = 50000,
        ["currency"] = "USD",
        ["amountUsdMinor"] = 50000,
        ["isStartingPrice"] = true,
        ["sourceUrl"] = "https://alpha.example/peo",
        ["verifiedOn"] = "2026-12-01",
    };
}
