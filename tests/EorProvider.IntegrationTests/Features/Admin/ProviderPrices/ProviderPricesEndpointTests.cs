using System.Net;
using EorProvider.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin.ProviderPrices;

/// <summary>
/// <c>/api/admin/providers/{id}/prices[/{priceId}]</c>: list, add (201), update and delete (204) prices. Seed: <see cref="SiteSeed"/>
/// (Alpha has one global EOR price, Beta none).
/// </summary>
public sealed class ProviderPricesEndpointTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { ImportApiKey = AdminClient.Key };
    private AdminApiClient _api = null!;
    private int _alphaId;
    private int _alphaPriceId;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        _alphaId = await AdminApiClient.IdAsync(_factory, "alpha-eor");
        _alphaPriceId = await _factory.QueryAsync(db => db.ProviderPrices.Where(p => p.ProviderId == _alphaId).Select(p => p.Id).SingleAsync());
        _api = new AdminApiClient(_factory);
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Get_Existing_ListsPrices()
    {
        var body = await AdminApiClient.JsonAsync(await _api.GetAsync($"/{_alphaId}/prices"));

        var price = body.EnumerateArray().Single();
        price.GetProperty("id").GetInt32().ShouldBe(_alphaPriceId);
        price.GetProperty("service").GetString().ShouldBe("Eor");
        price.GetProperty("status").GetString().ShouldBe("Published");
        price.GetProperty("amountMinor").GetInt64().ShouldBe(39900);
        price.GetProperty("verifiedOn").GetString().ShouldBe("2026-10-15");
    }

    [Fact]
    public async Task Get_Unknown_Returns404() =>
        (await _api.GetAsync("/999999/prices")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

    [Fact]
    public async Task Post_Valid_Returns201WithLocationAndStoresManualRow()
    {
        var response = await _api.PostAsync($"/{_alphaId}/prices", Price(country: "de", currency: "eur", service: "peo"));

        var body = await AdminApiClient.JsonAsync(response, HttpStatusCode.Created);
        var id = body.GetProperty("id").GetInt32();
        response.Headers.Location!.OriginalString.ShouldBe($"/api/admin/providers/{_alphaId}/prices/{id}");
        body.GetProperty("service").GetString().ShouldBe("Peo");
        body.GetProperty("countryCode").GetString().ShouldBe("DE");
        body.GetProperty("currency").GetString().ShouldBe("EUR");
        body.GetProperty("period").GetString().ShouldBe("PerEmployeeMonth"); // default
        body.GetProperty("billing").GetString().ShouldBe("Unknown"); // default
        body.GetProperty("sourceItemId").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
        var stored = await _factory.QueryAsync(db => db.ProviderPrices.AsNoTracking().SingleAsync(p => p.Id == id));
        stored.Service.ShouldBe(ServiceKind.Peo);
        stored.AmountMinor.ShouldBe(50000);
        stored.SourceUrl.ShouldBe("https://alpha.example/peo");
        stored.VerifiedOn.ShouldBe(new DateOnly(2026, 12, 1));
        stored.SourceItemId.ShouldBeNull();
        (await UpdatedAtAsync()).ShouldBeGreaterThan(SiteSeed.AlphaUpdated);
    }

    [Fact]
    public async Task Post_DoesNotRecomputeBasePrice()
    {
        await AdminApiClient.JsonAsync(await _api.PostAsync($"/{_alphaId}/prices", Price(service: "Eor", plan: "Lite")), HttpStatusCode.Created);

        (await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == _alphaId).Select(p => p.BasePriceUsd).SingleAsync())).ShouldBe(399);
    }

    public static TheoryData<string, object?, string> InvalidFields() => new()
    {
        { "service", null, "Required." },
        { "service", "Payroll", "Use one of: Eor, ContractorOfRecord, ContractorManagement, GlobalPayroll, Peo." },
        { "status", "Cheap", "Use one of: Published, QuoteOnly, NotDisclosed." },
        { "countryCode", "ZZ", "Unknown country. Use an ISO 3166-1 alpha-2 code, e.g. DE." },
        { "currency", "US", "Must be 3 letters (ISO 4217), e.g. USD." },
        { "currency", "U1D", "Must be 3 letters (ISO 4217), e.g. USD." },
        { "amountMinor", -1, "Must be between 0 and 9223372036854775807." },
        { "amountUsdMinor", -5, "Must be between 0 and 9223372036854775807." },
        { "period", "Weekly", "Use one of: PerEmployeeMonth, PerContractorMonth, PercentOfPayout." },
        { "billing", "Daily", "Use one of: Unknown, Monthly, Annual." },
        { "sourceUrl", "javascript:alert(1)", "Enter an absolute http:// or https:// URL." },
        { "plan", new string('p', 500), "At most" },
    };

    [Theory]
    [MemberData(nameof(InvalidFields))]
    public async Task Post_InvalidField_Returns400WithFieldError(string field, object? value, string message)
    {
        var body = Price();
        body[field] = value;

        var errors = await AdminApiClient.ErrorsAsync(await _api.PostAsync($"/{_alphaId}/prices", body));

        errors.Keys.ShouldBe([field]);
        errors[field].Single().ShouldStartWith(message);
        (await _factory.QueryAsync(db => db.ProviderPrices.CountAsync(p => p.ProviderId == _alphaId))).ShouldBe(1);
    }

    [Fact]
    public async Task Post_SameServiceCountryAndPlanInOtherCase_Returns400AtPlan()
    {
        await AdminApiClient.JsonAsync(await _api.PostAsync($"/{_alphaId}/prices", Price(plan: "Core")), HttpStatusCode.Created);

        var errors = await AdminApiClient.ErrorsAsync(await _api.PostAsync($"/{_alphaId}/prices", Price(plan: "CORE")));

        errors.Keys.ShouldBe(["plan"]);
    }

    [Fact]
    public async Task Post_SameKeyAsSeededGlobalPrice_Returns400AtPlan() =>
        (await AdminApiClient.ErrorsAsync(await _api.PostAsync($"/{_alphaId}/prices", Price(service: "Eor")))).Keys.ShouldBe(["plan"]);

    [Fact]
    public async Task Post_NullBody_Returns400() =>
        (await AdminApiClient.ErrorsAsync(await _api.PostAsync($"/{_alphaId}/prices", "null"))).Keys.ShouldBe(["body"]);

    [Fact]
    public async Task Post_UnknownProvider_Returns404() =>
        (await _api.PostAsync("/999999/prices", Price())).StatusCode.ShouldBe(HttpStatusCode.NotFound);

    [Fact]
    public async Task Put_ImportedPrice_UpdatesAndMakesItManual()
    {
        await LinkToSourceItemAsync();

        var body = await AdminApiClient.JsonAsync(await _api.PutAsync($"/{_alphaId}/prices/{_alphaPriceId}", Price(service: "Eor", amount: 45000)));

        body.GetProperty("amountMinor").GetInt64().ShouldBe(45000);
        var stored = await _factory.QueryAsync(db => db.ProviderPrices.AsNoTracking().SingleAsync(p => p.Id == _alphaPriceId));
        stored.AmountMinor.ShouldBe(45000);
        stored.SourceItemId.ShouldBeNull();
        (await UpdatedAtAsync()).ShouldBeGreaterThan(SiteSeed.AlphaUpdated);
    }

    [Fact]
    public async Task Put_OwnNaturalKey_IsNotADuplicate() =>
        (await _api.PutAsync($"/{_alphaId}/prices/{_alphaPriceId}", Price(service: "Eor"))).StatusCode.ShouldBe(HttpStatusCode.OK);

    [Fact]
    public async Task Put_PriceOfAnotherProvider_Returns404AndKeepsIt()
    {
        var betaId = await AdminApiClient.IdAsync(_factory, "beta-eor");

        (await _api.PutAsync($"/{betaId}/prices/{_alphaPriceId}", Price())).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await _factory.QueryAsync(db => db.ProviderPrices.SingleAsync(p => p.Id == _alphaPriceId))).AmountMinor.ShouldBe(39900);
    }

    [Fact]
    public async Task Put_UnknownPrice_Returns404() =>
        (await _api.PutAsync($"/{_alphaId}/prices/999999", Price())).StatusCode.ShouldBe(HttpStatusCode.NotFound);

    [Fact]
    public async Task Put_Invalid_Returns400AndKeepsStoredRow()
    {
        (await AdminApiClient.ErrorsAsync(await _api.PutAsync($"/{_alphaId}/prices/{_alphaPriceId}", Price(currency: "dollars"))))
            .Keys.ShouldBe(["currency"]);

        (await _factory.QueryAsync(db => db.ProviderPrices.SingleAsync(p => p.Id == _alphaPriceId))).Currency.ShouldBe("USD");
    }

    [Fact]
    public async Task Delete_Existing_Returns204AndRemovesRow()
    {
        (await _api.DeleteAsync($"/{_alphaId}/prices/{_alphaPriceId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await _factory.QueryAsync(db => db.ProviderPrices.AnyAsync(p => p.Id == _alphaPriceId))).ShouldBeFalse();
        (await UpdatedAtAsync()).ShouldBeGreaterThan(SiteSeed.AlphaUpdated);
    }

    [Fact]
    public async Task Delete_PriceOfAnotherProvider_Returns404()
    {
        var betaId = await AdminApiClient.IdAsync(_factory, "beta-eor");

        (await _api.DeleteAsync($"/{betaId}/prices/{_alphaPriceId}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await _factory.QueryAsync(db => db.ProviderPrices.AnyAsync(p => p.Id == _alphaPriceId))).ShouldBeTrue();
    }

    private Task<DateTimeOffset> UpdatedAtAsync() =>
        _factory.QueryAsync(db => db.Providers.Where(p => p.Id == _alphaId).Select(p => p.UpdatedAt).SingleAsync());

    private async Task LinkToSourceItemAsync()
    {
        await _factory.SeedAsync(db => db.Sources.Add(new Source
        {
            Key = "besteor",
            Name = "Best EOR",
            BaseUrl = "https://besteor.example",
            Items = [new SourceItem { Url = "https://besteor.example/alpha", ContentHash = new string('a', 64), ProviderId = _alphaId }],
        }));
        var itemId = await _factory.QueryAsync(db => db.SourceItems.Select(i => i.Id).SingleAsync());
        await _factory.QueryAsync(db => db.ProviderPrices.Where(p => p.Id == _alphaPriceId).ExecuteUpdateAsync(s => s.SetProperty(p => p.SourceItemId, itemId)));
    }

    /// <summary>A valid price body; defaults to a PEO price in USD with source and date.</summary>
    private static Dictionary<string, object?> Price(
        string service = "Peo", string? plan = null, string? country = null, string currency = "USD", long amount = 50000) => new()
        {
            ["service"] = service,
            ["plan"] = plan,
            ["countryCode"] = country,
            ["status"] = "Published",
            ["amountMinor"] = amount,
            ["currency"] = currency,
            ["amountUsdMinor"] = amount,
            ["isStartingPrice"] = true,
            ["sourceUrl"] = "https://alpha.example/peo",
            ["verifiedOn"] = "2026-12-01",
        };
}
