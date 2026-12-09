using System.Net;
using EorProvider.Api.Features.Admin.ProviderPrices;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin.ProviderPrices;

/// <summary>
/// <c>POST /api/admin/providers/{id}/prices</c>, <c>PUT/DELETE .../prices/{priceId}</c>. Seed: <see cref="SiteSeed"/> (Alpha has one
/// global EOR price, $399; Beta has none).
/// </summary>
public sealed class ProviderPricesEndpointTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { ImportApiKey = AdminClient.Key };
    private AdminApiClient _api = null!;
    private int _alphaId;
    private int _betaId;
    private int _alphaPriceId;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        _alphaId = await _factory.QueryAsync(db => db.Providers.Where(p => p.Slug == "alpha-eor").Select(p => p.Id).SingleAsync());
        _betaId = await _factory.QueryAsync(db => db.Providers.Where(p => p.Slug == "beta-eor").Select(p => p.Id).SingleAsync());
        _alphaPriceId = await _factory.QueryAsync(db => db.ProviderPrices.Where(f => f.ProviderId == _alphaId).Select(f => f.Id).SingleAsync());
        _api = new AdminApiClient(_factory);
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    // ---- POST ----

    [Fact]
    public async Task Post_Valid_Returns201WithRowAndLocation()
    {
        var response = await PostAsync(_betaId, Body());

        var row = await AdminApiClient.ReadAsync<ProviderPriceRow>(response, HttpStatusCode.Created);
        (row.Service, row.Plan, row.CountryCode, row.Status, row.Amount, row.Currency, row.AmountUsd)
            .ShouldBe(("eor", "Growth", "DE", "published", 599.5m, "USD", 599.5m));
        (row.Period, row.Billing, row.IsStartingPrice, row.AsStated, row.SourceUrl, row.VerifiedOn, row.Manual)
            .ShouldBe(("per-employee-month", "annual", true, "$599.50 /mo", "https://beta.example/pricing", new DateOnly(2026, 11, 1), true));
        response.Headers.Location.ShouldNotBeNull().OriginalString.ShouldBe($"/api/admin/providers/{_betaId}/prices/{row.Id}");
    }

    [Fact]
    public async Task Post_Valid_StoresMinorUnits()
    {
        var row = await AdminApiClient.ReadAsync<ProviderPriceRow>(await PostAsync(_betaId, Body()), HttpStatusCode.Created);

        var stored = await _factory.QueryAsync(db => db.ProviderPrices.SingleAsync(f => f.Id == row.Id));
        (stored.AmountMinor, stored.AmountUsdMinor, stored.SourceItemId).ShouldBe((59950L, 59950L, (int?)null));
    }

    [Fact]
    public async Task Post_UsdWithDifferentAmountUsd_UsesAmount()
    {
        var response = await PostAsync(_betaId, Body() with { AmountUsd = 1m });

        (await AdminApiClient.ReadAsync<ProviderPriceRow>(response, HttpStatusCode.Created)).AmountUsd.ShouldBe(599.5m);
    }

    [Fact]
    public async Task Post_OtherCurrencyWithAmountUsd_KeepsBoth()
    {
        var response = await PostAsync(_betaId, Body() with { Currency = "eur", Amount = 500m, AmountUsd = 540m });

        var row = await AdminApiClient.ReadAsync<ProviderPriceRow>(response, HttpStatusCode.Created);
        (row.Amount, row.Currency, row.AmountUsd).ShouldBe((500m, "EUR", 540m));
    }

    [Fact]
    public async Task Post_OtherCurrencyWithoutAmountUsd_HasNoUsdAmount()
    {
        var response = await PostAsync(_betaId, Body() with { Currency = "EUR", Amount = 500m });

        (await AdminApiClient.ReadAsync<ProviderPriceRow>(response, HttpStatusCode.Created)).AmountUsd.ShouldBeNull();
    }

    [Theory]
    [InlineData("employer-of-record")]
    [InlineData("Eor")]
    public async Task Post_EorServiceAliases_StoreEor(string service)
    {
        var response = await PostAsync(_betaId, Body() with { Service = service });

        (await AdminApiClient.ReadAsync<ProviderPriceRow>(response, HttpStatusCode.Created)).Service.ShouldBe("eor");
    }

    [Fact]
    public async Task Post_QuoteOnlyWithoutAmount_Returns201()
    {
        var response = await PostAsync(_betaId, new ProviderPriceRequest { Service = "global-payroll", Status = "quote-only" });

        var row = await AdminApiClient.ReadAsync<ProviderPriceRow>(response, HttpStatusCode.Created);
        (row.Service, row.Status, row.Amount, row.Currency, row.Period, row.Billing, row.IsStartingPrice)
            .ShouldBe(("global-payroll", "quote-only", (decimal?)null, (string?)null, "per-employee-month", "unknown", false));
    }

    [Fact]
    public async Task Post_DuplicateServiceCountryAndPlan_Returns400AtPlan()
    {
        var response = await PostAsync(_alphaId, new ProviderPriceRequest { Service = "eor", Status = "published", Amount = 450m, Currency = "USD" });

        var errors = await AdminApiClient.ErrorsAsync(response);
        errors.Keys.ShouldBe(["plan"]);
        errors["plan"].ShouldHaveSingleItem().ShouldContain($"Price {_alphaPriceId}", Case.Sensitive);
    }

    [Fact]
    public async Task Post_SameServiceOtherCountry_Returns201()
    {
        var response = await PostAsync(_alphaId, new ProviderPriceRequest { Service = "eor", Status = "published", CountryCode = "de", Amount = 450m, Currency = "USD" });

        (await AdminApiClient.ReadAsync<ProviderPriceRow>(response, HttpStatusCode.Created)).CountryCode.ShouldBe("DE");
    }

    [Theory]
    [InlineData("""{"service":"eor","status":"published","amount":599.505,"currency":"USD"}""", "amount")]
    [InlineData("""{"service":"eor","status":"published","amount":-1,"currency":"USD"}""", "amount")]
    [InlineData("""{"service":"eor","status":"published","amount":1000000001,"currency":"USD"}""", "amount")]
    [InlineData("""{"service":"eor","status":"published","amount":599}""", "currency")]
    [InlineData("""{"service":"eor","status":"published","amount":599,"currency":"US"}""", "currency")]
    [InlineData("""{"service":"eor","status":"published","amount":599,"currency":"U5D"}""", "currency")]
    [InlineData("""{"service":"eor","status":"published","amount":599,"currency":"EUR","amountUsd":1.001}""", "amountUsd")]
    [InlineData("""{"service":"eor","status":"published","countryCode":"XX"}""", "countryCode")]
    [InlineData("""{"status":"published"}""", "service")]
    [InlineData("""{"service":"hr","status":"published"}""", "service")]
    [InlineData("""{"service":"eor"}""", "status")]
    [InlineData("""{"service":"eor","status":"free"}""", "status")]
    [InlineData("""{"service":"eor","status":"published","period":"weekly"}""", "period")]
    [InlineData("""{"service":"eor","status":"published","billing":"daily"}""", "billing")]
    [InlineData("""{"service":"eor","status":"published","sourceUrl":"nope"}""", "sourceUrl")]
    [InlineData("""{"service":"eor","status":"published","amount":"lots"}""", "amount")]
    public async Task Post_Invalid_Returns400AtField(string json, string field)
    {
        var response = await _api.SendJsonTextAsync(HttpMethod.Post, Url(_betaId), json);

        (await AdminApiClient.ErrorsAsync(response)).Keys.ShouldBe([field]);
    }

    [Fact]
    public async Task Post_Invalid_StoresNothing()
    {
        await _api.SendJsonTextAsync(HttpMethod.Post, Url(_betaId), """{"service":"eor","status":"published","amount":599.505,"currency":"USD"}""");

        (await _factory.QueryAsync(db => db.ProviderPrices.CountAsync(f => f.ProviderId == _betaId))).ShouldBe(0);
    }

    [Fact]
    public async Task Post_UnknownProvider_Returns404()
    {
        var response = await PostAsync(999_999, Body());

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Post_DoesNotRecomputeBasePrice()
    {
        await PostAsync(_betaId, Body() with { CountryCode = null, Plan = null, Amount = 100m });

        (await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == _betaId).Select(p => p.BasePriceUsd).SingleAsync())).ShouldBe(599);
    }

    // ---- PUT ----

    [Fact]
    public async Task Put_OwnPrice_Returns200AndReplacesEveryField()
    {
        var response = await PutAsync(_alphaId, _alphaPriceId, new ProviderPriceRequest { Service = "eor", Status = "quote-only" });

        var row = await AdminApiClient.ReadAsync<ProviderPriceRow>(response);
        (row.Id, row.Status, row.Amount, row.Currency, row.SourceUrl, row.VerifiedOn, row.IsStartingPrice)
            .ShouldBe((_alphaPriceId, "quote-only", (decimal?)null, (string?)null, (string?)null, (DateOnly?)null, false));
    }

    [Fact]
    public async Task Put_KeepingOwnNaturalKey_IsNotADuplicate()
    {
        var response = await PutAsync(_alphaId, _alphaPriceId, new ProviderPriceRequest { Service = "eor", Status = "published", Amount = 450m, Currency = "USD" });

        (await AdminApiClient.ReadAsync<ProviderPriceRow>(response)).Amount.ShouldBe(450m);
    }

    [Fact]
    public async Task Put_ToNaturalKeyOfAnotherPrice_Returns400AtPlan()
    {
        var other = await AdminApiClient.ReadAsync<ProviderPriceRow>(
            await PostAsync(_alphaId, new ProviderPriceRequest { Service = "eor", Status = "published", Plan = "Growth" }), HttpStatusCode.Created);

        var response = await PutAsync(_alphaId, other.Id, new ProviderPriceRequest { Service = "eor", Status = "published" });

        (await AdminApiClient.ErrorsAsync(response)).Keys.ShouldBe(["plan"]);
    }

    [Fact]
    public async Task Put_AnotherProvidersPrice_Returns404AndChangesNothing()
    {
        var response = await PutAsync(_betaId, _alphaPriceId, Body());

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var stored = await _factory.QueryAsync(db => db.ProviderPrices.SingleAsync(f => f.Id == _alphaPriceId));
        (stored.ProviderId, stored.AmountMinor).ShouldBe((_alphaId, (long?)39900));
    }

    [Fact]
    public async Task Put_UnknownPrice_Returns404()
    {
        var response = await PutAsync(_alphaId, 999_999, Body());

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Put_UnknownProvider_Returns404()
    {
        var response = await PutAsync(999_999, _alphaPriceId, Body());

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Put_Invalid_Returns400()
    {
        var response = await _api.SendJsonTextAsync(HttpMethod.Put, Url(_alphaId, _alphaPriceId), """{"service":"eor","status":"published","amount":1.234,"currency":"USD"}""");

        (await AdminApiClient.ErrorsAsync(response)).Keys.ShouldBe(["amount"]);
    }

    // ---- DELETE ----

    [Fact]
    public async Task Delete_OwnPrice_Returns204AndRemovesRow()
    {
        var response = await _api.DeleteAsync(Url(_alphaId, _alphaPriceId));

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _factory.QueryAsync(db => db.ProviderPrices.AnyAsync(f => f.Id == _alphaPriceId))).ShouldBeFalse();
    }

    [Fact]
    public async Task Delete_AnotherProvidersPrice_Returns404AndKeepsRow()
    {
        var response = await _api.DeleteAsync(Url(_betaId, _alphaPriceId));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _factory.QueryAsync(db => db.ProviderPrices.AnyAsync(f => f.Id == _alphaPriceId))).ShouldBeTrue();
    }

    [Fact]
    public async Task Delete_UnknownPrice_Returns404()
    {
        var response = await _api.DeleteAsync(Url(_alphaId, 999_999));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    // ---- helpers ----

    private static ProviderPriceRequestBody Body() => new(
        "eor", "Growth", "DE", "published", 599.5m, "USD", null, "per-employee-month", "annual", true, "$599.50 /mo",
        "https://beta.example/pricing", new DateOnly(2026, 11, 1));

    private static string Url(int id) => AdminApiClient.Providers($"/{id}/prices");

    private static string Url(int id, int priceId) => AdminApiClient.Providers($"/{id}/prices/{priceId}");

    private Task<HttpResponseMessage> PostAsync(int id, object body) => _api.SendAsync(HttpMethod.Post, Url(id), body);

    private Task<HttpResponseMessage> PutAsync(int id, int priceId, object body) => _api.SendAsync(HttpMethod.Put, Url(id, priceId), body);

    /// <summary>A full price body as a record, so tests can vary one field with <c>with</c>.</summary>
    private sealed record ProviderPriceRequestBody(
        string? Service,
        string? Plan,
        string? CountryCode,
        string? Status,
        decimal? Amount,
        string? Currency,
        decimal? AmountUsd,
        string? Period,
        string? Billing,
        bool? IsStartingPrice,
        string? AsStated,
        string? SourceUrl,
        DateOnly? VerifiedOn);
}
