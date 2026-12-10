using System.Net;
using EorProvider.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin.ProviderCountries;

/// <summary>
/// <c>/api/admin/providers/{id}/countries[/{code}]</c>: list, upsert by ISO code and delete (204). Seed: <see cref="SiteSeed"/>
/// (Alpha covers US with an owned entity).
/// </summary>
public sealed class ProviderCountriesEndpointTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { ImportApiKey = AdminClient.Key };
    private AdminApiClient _api = null!;
    private int _alphaId;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        _alphaId = await AdminApiClient.IdAsync(_factory, "alpha-eor");
        _api = new AdminApiClient(_factory);
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Get_Existing_ListsCountriesWithNames()
    {
        var row = (await AdminApiClient.JsonAsync(await _api.GetAsync($"/{_alphaId}/countries"))).EnumerateArray().Single();

        row.GetProperty("countryCode").GetString().ShouldBe("US");
        row.GetProperty("countryName").GetString().ShouldBe("United States");
        row.GetProperty("coverage").GetString().ShouldBe("OwnedEntity");
    }

    [Fact]
    public async Task Get_Unknown_Returns404() =>
        (await _api.GetAsync("/999999/countries")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

    [Fact]
    public async Task Put_NewLowercaseCode_AddsManualRow()
    {
        var body = await AdminApiClient.JsonAsync(await _api.PutAsync($"/{_alphaId}/countries/de", Country("partner")));

        body.GetProperty("countryCode").GetString().ShouldBe("DE");
        body.GetProperty("countryName").GetString().ShouldBe("Germany");
        body.GetProperty("coverage").GetString().ShouldBe("Partner");
        var stored = await _factory.QueryAsync(db => db.ProviderCountries.AsNoTracking().SingleAsync(c => c.ProviderId == _alphaId && c.CountryCode == "DE"));
        stored.LegalEntityName.ShouldBe("Alpha GmbH");
        stored.SourceUrl.ShouldBe("https://alpha.example/de");
        stored.VerifiedOn.ShouldBe(new DateOnly(2026, 12, 1));
        stored.SourceItemId.ShouldBeNull();
        (await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == _alphaId).Select(p => p.UpdatedAt).SingleAsync()))
            .ShouldBeGreaterThan(SiteSeed.AlphaUpdated);
    }

    [Fact]
    public async Task Put_Existing_UpdatesInPlace()
    {
        await AdminApiClient.JsonAsync(await _api.PutAsync($"/{_alphaId}/countries/US", Country("Partner")));

        var rows = await _factory.QueryAsync(db => db.ProviderCountries.AsNoTracking().Where(c => c.ProviderId == _alphaId).ToListAsync());
        rows.Count.ShouldBe(1);
        rows[0].Coverage.ShouldBe(CountryCoverage.Partner);
    }

    [Fact]
    public async Task Put_DoesNotRecomputeCountriesCovered()
    {
        await AdminApiClient.JsonAsync(await _api.PutAsync($"/{_alphaId}/countries/DE", Country()));

        (await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == _alphaId).Select(p => p.CountriesCovered).SingleAsync())).ShouldBe(100);
    }

    [Theory]
    [InlineData("ZZ")]
    [InlineData("Germany")]
    [InlineData("DEU")]
    public async Task Put_UnknownCode_Returns400AtCountryCode(string code)
    {
        var errors = await AdminApiClient.ErrorsAsync(await _api.PutAsync($"/{_alphaId}/countries/{code}", Country()));

        errors.Keys.ShouldContain("countryCode");
        (await _factory.QueryAsync(db => db.ProviderCountries.CountAsync(c => c.ProviderId == _alphaId))).ShouldBe(1);
    }

    [Fact]
    public async Task Put_InvalidCoverageAndUrl_Returns400WithBothKeys()
    {
        var body = Country("Owned");
        body["sourceUrl"] = "alpha.example/de";

        var errors = await AdminApiClient.ErrorsAsync(await _api.PutAsync($"/{_alphaId}/countries/DE", body));

        errors.Keys.ShouldBe(["coverage", "sourceUrl"], ignoreOrder: true);
        errors["coverage"].ShouldBe(["Use one of: Unknown, OwnedEntity, Partner."]);
    }

    [Fact]
    public async Task Put_NullBody_Returns400() =>
        (await AdminApiClient.ErrorsAsync(await _api.PutAsync($"/{_alphaId}/countries/DE", "null"))).Keys.ShouldBe(["body"]);

    [Fact]
    public async Task Put_UnknownProvider_Returns404() =>
        (await _api.PutAsync("/999999/countries/DE", Country())).StatusCode.ShouldBe(HttpStatusCode.NotFound);

    [Fact]
    public async Task Delete_ExistingLowercase_Returns204()
    {
        (await _api.DeleteAsync($"/{_alphaId}/countries/us")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await _factory.QueryAsync(db => db.ProviderCountries.CountAsync(c => c.ProviderId == _alphaId))).ShouldBe(0);
    }

    [Fact]
    public async Task Delete_NotCovered_Returns404() =>
        (await _api.DeleteAsync($"/{_alphaId}/countries/DE")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

    private static Dictionary<string, object?> Country(string coverage = "OwnedEntity") => new()
    {
        ["coverage"] = coverage,
        ["legalEntityName"] = "Alpha GmbH",
        ["sourceUrl"] = "https://alpha.example/de",
        ["verifiedOn"] = "2026-12-01",
    };
}
