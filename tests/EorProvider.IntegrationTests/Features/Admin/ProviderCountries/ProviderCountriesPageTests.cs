using System.Net;
using EorProvider.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin.ProviderCountries;

/// <summary>Countries tab <c>/{Admin:Path}/providers/{id}/countries</c>: list, upsert (posted <c>code</c>), delete. Seed: <see cref="SiteSeed"/> (Alpha covers US).</summary>
public sealed class ProviderCountriesPageTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { AdminPath = AdminClient.Path, ImportApiKey = AdminClient.Key };
    private AdminClient _admin = null!;
    private int _alphaId;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        _alphaId = await AdminApiClient.IdAsync(_factory, "alpha-eor");
        _admin = await new AdminClient(_factory).SignedInAsync();
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    private string TabUrl => _admin.Url($"providers/{_alphaId}/countries");

    [Fact]
    public async Task Get_ListsCountries()
    {
        var html = await _admin.ReadAsync(TabUrl);

        html.ShouldContain("United States (US)");
        html.ShouldContain($"action=\"{TabUrl}?handler=delete&code=US\"", Case.Sensitive);
    }

    [Fact]
    public async Task Get_Edit_PreselectsCountry() =>
        (await _admin.ReadAsync($"{TabUrl}?edit=us")).ShouldContain("<option value=\"US\" selected=\"selected\">", Case.Sensitive);

    [Fact]
    public async Task PostUpsert_New_AddsAndRedirectsWithNotice()
    {
        var response = await _admin.PostFormAsync($"{TabUrl}?handler=upsert", Country("DE"), TabUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldBe(TabUrl + "?notice=saved");
        var added = await _factory.QueryAsync(db => db.ProviderCountries.AsNoTracking().SingleAsync(c => c.ProviderId == _alphaId && c.CountryCode == "DE"));
        added.Coverage.ShouldBe(CountryCoverage.Partner);
        added.LegalEntityName.ShouldBe("Alpha GmbH");
        added.SourceItemId.ShouldBeNull();
    }

    [Fact]
    public async Task PostUpsert_NoCountry_Returns400WithPostedValues()
    {
        var response = await _admin.PostFormAsync($"{TabUrl}?handler=upsert", Country(""), TabUrl);

        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, html);
        html.ShouldContain("Fix the errors below; nothing was saved.");
        html.ShouldContain("value=\"Alpha GmbH\"", Case.Sensitive);
        (await _factory.QueryAsync(db => db.ProviderCountries.CountAsync(c => c.ProviderId == _alphaId))).ShouldBe(1);
    }

    [Fact]
    public async Task PostDelete_Existing_DeletesAndRedirects()
    {
        var response = await _admin.PostFormAsync($"{TabUrl}?handler=delete&code=US", [], TabUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldBe(TabUrl + "?notice=deleted");
        (await _factory.QueryAsync(db => db.ProviderCountries.CountAsync(c => c.ProviderId == _alphaId))).ShouldBe(0);
    }

    [Fact]
    public async Task PostDelete_NotCovered_Returns404() =>
        (await _admin.PostFormAsync($"{TabUrl}?handler=delete&code=DE", [], TabUrl)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

    private static List<KeyValuePair<string, string>> Country(string code) =>
    [
        new("code", code),
        new("Input.Coverage", "Partner"),
        new("Input.LegalEntityName", "Alpha GmbH"),
        new("Input.SourceUrl", "https://alpha.example/de"),
        new("Input.VerifiedOn", "2026-12-01"),
    ];
}
