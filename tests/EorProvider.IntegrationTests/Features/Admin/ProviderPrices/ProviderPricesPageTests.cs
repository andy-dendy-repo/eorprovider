using System.Net;
using EorProvider.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin.ProviderPrices;

/// <summary>
/// Prices tab <c>/{Admin:Path}/providers/{id}/prices</c>: list, add, edit and delete through the same handler as the admin API
/// (same messages), PRG with a notice, 400 with the posted values. Seed: <see cref="SiteSeed"/> (Alpha has one EOR price).
/// </summary>
public sealed class ProviderPricesPageTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { AdminPath = AdminClient.Path, ImportApiKey = AdminClient.Key };
    private AdminClient _admin = null!;
    private int _alphaId;
    private int _priceId;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        _alphaId = await AdminApiClient.IdAsync(_factory, "alpha-eor");
        _priceId = await _factory.QueryAsync(db => db.ProviderPrices.Where(p => p.ProviderId == _alphaId).Select(p => p.Id).SingleAsync());
        _admin = await new AdminClient(_factory).SignedInAsync();
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    private string TabUrl => _admin.Url($"providers/{_alphaId}/prices");

    [Fact]
    public async Task Get_ListsPricesAndAddForm()
    {
        var html = await _admin.ReadAsync(TabUrl);

        html.ShouldContain("399.00 USD");
        html.ShouldContain($"action=\"{TabUrl}?handler=add\"", Case.Sensitive);
        html.ShouldContain($"action=\"{TabUrl}?handler=delete&priceId={_priceId}\"", Case.Sensitive);
        html.ShouldContain("Add a price");
    }

    [Fact]
    public async Task Get_Edit_PrefillsFormAndPostsToUpdate()
    {
        var html = await _admin.ReadAsync($"{TabUrl}?edit={_priceId}");

        html.ShouldContain($"action=\"{TabUrl}?handler=update&amp;priceId={_priceId}\"", Case.Sensitive); // an attribute value from C#: HTML-encoded
        html.ShouldContain("value=\"https://alpha.example/pricing\"", Case.Sensitive);
        html.ShouldContain("value=\"2026-10-15\"", Case.Sensitive);
    }

    [Fact]
    public async Task Get_Unknown_Returns404() =>
        (await _admin.GetAsync(_admin.Url("providers/999999/prices"))).StatusCode.ShouldBe(HttpStatusCode.NotFound);

    [Fact]
    public async Task PostAdd_Valid_AddsManualRowAndRedirectsWithNotice()
    {
        var response = await _admin.PostFormAsync($"{TabUrl}?handler=add", Price(), TabUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldBe(TabUrl + "?notice=added");
        var added = await _factory.QueryAsync(db => db.ProviderPrices.AsNoTracking().SingleAsync(p => p.ProviderId == _alphaId && p.Service == ServiceKind.Peo));
        added.AmountMinor.ShouldBe(50000);
        added.CountryCode.ShouldBe("DE");
        added.VerifiedOn.ShouldBe(new DateOnly(2026, 12, 1));
        added.SourceItemId.ShouldBeNull();
        (await _admin.ReadAsync(AdminClient.Location(response))).ShouldContain("Added. Public pages show the change now.");
    }

    [Fact]
    public async Task PostAdd_Invalid_Returns400WithPostedValuesAndAddsNothing()
    {
        var fields = Price().Where(f => f.Key != "Input.Currency").Append(new("Input.Currency", "DOLLARS")).ToList();

        var response = await _admin.PostFormAsync($"{TabUrl}?handler=add", fields, TabUrl);

        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, html);
        html.ShouldContain("Fix the errors below; nothing was saved.");
        html.ShouldContain("value=\"DOLLARS\"", Case.Sensitive);
        html.ShouldContain("value=\"https://alpha.example/peo\"", Case.Sensitive);
        (await _factory.QueryAsync(db => db.ProviderPrices.CountAsync(p => p.ProviderId == _alphaId))).ShouldBe(1);
    }

    [Fact]
    public async Task PostAdd_NonNumericAmount_Returns400()
    {
        var fields = Price().Where(f => f.Key != "Input.AmountMinor").Append(new("Input.AmountMinor", "lots")).ToList();

        var response = await _admin.PostFormAsync($"{TabUrl}?handler=add", fields, TabUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await _factory.QueryAsync(db => db.ProviderPrices.CountAsync(p => p.ProviderId == _alphaId))).ShouldBe(1);
    }

    [Theory]
    [InlineData("Input.Currency", "currency", "US1")]
    [InlineData("Input.CountryCode", "countryCode", "ZZ")]
    [InlineData("Input.Status", "status", "Cheap")]
    public async Task PostAdd_Invalid_SameMessageAsApi(string formField, string jsonField, string value)
    {
        var page = await _admin.PostFormAsync(
            $"{TabUrl}?handler=add", Price().Where(f => f.Key != formField).Append(new(formField, value)).ToList(), TabUrl);
        var body = Price().Where(f => f.Key != formField).Append(new(formField, value))
            .ToDictionary(f => char.ToLowerInvariant(f.Key[6]) + f.Key[7..], f => (object?)f.Value);
        body["amountMinor"] = 50000;
        body["amountUsdMinor"] = 50000;
        body["isStartingPrice"] = true;

        var api = await AdminApiClient.ErrorsAsync(await new AdminApiClient(_factory).PostAsync($"/{_alphaId}/prices", body));

        api.Keys.ShouldBe([jsonField]);
        var message = api[jsonField].Single();
        page.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        System.Net.WebUtility.HtmlDecode(await page.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain(message, Case.Sensitive);
    }

    [Fact]
    public async Task PostUpdate_Valid_SavesAndRedirects()
    {
        var fields = Price().Where(f => f.Key is not ("Input.Service" or "Input.CountryCode")).Append(new("Input.Service", "Eor")).ToList();

        var response = await _admin.PostFormAsync($"{TabUrl}?handler=update&priceId={_priceId}", fields, TabUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldBe(TabUrl + "?notice=saved");
        (await _factory.QueryAsync(db => db.ProviderPrices.SingleAsync(p => p.Id == _priceId))).AmountMinor.ShouldBe(50000);
    }

    [Fact]
    public async Task PostUpdate_UnknownPrice_Returns404() =>
        (await _admin.PostFormAsync($"{TabUrl}?handler=update&priceId=999999", Price(), TabUrl)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

    [Fact]
    public async Task PostDelete_Existing_DeletesAndRedirects()
    {
        var response = await _admin.PostFormAsync($"{TabUrl}?handler=delete&priceId={_priceId}", [], TabUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldBe(TabUrl + "?notice=deleted");
        (await _factory.QueryAsync(db => db.ProviderPrices.AnyAsync(p => p.Id == _priceId))).ShouldBeFalse();
    }

    [Fact]
    public async Task PostAdd_Anonymous_RedirectsToLoginAndAddsNothing()
    {
        var anonymous = new AdminClient(_factory);

        var response = await anonymous.PostRawAsync($"{TabUrl}?handler=add", Price());

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldStartWith(anonymous.Url("login"), Case.Sensitive);
        (await _factory.QueryAsync(db => db.ProviderPrices.CountAsync(p => p.ProviderId == _alphaId))).ShouldBe(1);
    }

    private static List<KeyValuePair<string, string>> Price() =>
    [
        new("Input.Service", "Peo"),
        new("Input.CountryCode", "DE"),
        new("Input.Plan", ""),
        new("Input.Status", "Published"),
        new("Input.AmountMinor", "50000"),
        new("Input.Currency", "USD"),
        new("Input.AmountUsdMinor", "50000"),
        new("Input.Period", "PerEmployeeMonth"),
        new("Input.Billing", "Monthly"),
        new("Input.IsStartingPrice", "true"),
        new("Input.AsStated", "$500 /mo"),
        new("Input.SourceUrl", "https://alpha.example/peo"),
        new("Input.VerifiedOn", "2026-12-01"),
    ];
}
