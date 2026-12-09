using System.Net;
using EorProvider.Api.Features.Admin.ProviderCountries;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin.ProviderCountries;

/// <summary><c>PUT/DELETE /api/admin/providers/{id}/countries/{code}</c>. Seed: <see cref="SiteSeed"/> (Alpha has a US row).</summary>
public sealed class ProviderCountriesEndpointTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { ImportApiKey = AdminClient.Key };
    private AdminApiClient _api = null!;
    private int _alphaId;
    private int _betaId;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        _alphaId = await _factory.QueryAsync(db => db.Providers.Where(p => p.Slug == "alpha-eor").Select(p => p.Id).SingleAsync());
        _betaId = await _factory.QueryAsync(db => db.Providers.Where(p => p.Slug == "beta-eor").Select(p => p.Id).SingleAsync());
        _api = new AdminApiClient(_factory);
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Put_NewCountry_Returns201WithRowAndLocation()
    {
        var response = await PutAsync(_alphaId, "DE", Body());

        var row = await AdminApiClient.ReadAsync<ProviderCountryRow>(response, HttpStatusCode.Created);
        (row.CountryCode, row.CountryName, row.Coverage, row.LegalEntityName, row.SourceUrl, row.VerifiedOn, row.Manual)
            .ShouldBe(("DE", "Germany", "partner", "Acme GmbH", "https://alpha.example/de", new DateOnly(2026, 11, 1), true));
        response.Headers.Location.ShouldNotBeNull().OriginalString.ShouldBe($"/api/admin/providers/{_alphaId}/countries/DE");
    }

    [Fact]
    public async Task Put_ExistingCountry_Returns200AndReplacesRow()
    {
        var response = await PutAsync(_alphaId, "US", Body());

        var row = await AdminApiClient.ReadAsync<ProviderCountryRow>(response);
        row.Coverage.ShouldBe("partner");
        (await CountAsync(_alphaId)).ShouldBe(1);
    }

    [Fact]
    public async Task Put_SameCountryTwice_SecondReturns200()
    {
        await PutAsync(_alphaId, "DE", Body());

        var response = await PutAsync(_alphaId, "DE", Body());

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await CountAsync(_alphaId)).ShouldBe(2);
    }

    [Fact]
    public async Task Put_LowerCaseCode_StoresUpperCase()
    {
        var response = await PutAsync(_alphaId, "de", Body());

        (await AdminApiClient.ReadAsync<ProviderCountryRow>(response, HttpStatusCode.Created)).CountryCode.ShouldBe("DE");
    }

    [Fact]
    public async Task Put_NoCoverage_DefaultsToUnknown()
    {
        var response = await PutAsync(_alphaId, "DE", new { });

        (await AdminApiClient.ReadAsync<ProviderCountryRow>(response, HttpStatusCode.Created)).Coverage.ShouldBe("unknown");
    }

    [Fact]
    public async Task Put_DoesNotChangeCountriesCovered()
    {
        await PutAsync(_alphaId, "DE", Body());

        (await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == _alphaId).Select(p => p.CountriesCovered).SingleAsync())).ShouldBe(100);
    }

    [Theory]
    [InlineData("XX")]
    [InlineData("DEU")]
    [InlineData("Germany")]
    public async Task Put_UnknownCountryCode_Returns400AtCode(string code)
    {
        var response = await PutAsync(_alphaId, code, Body());

        (await AdminApiClient.ErrorsAsync(response)).Keys.ShouldBe(["code"]);
    }

    [Theory]
    [InlineData("""{"coverage":"everywhere"}""", "coverage")]
    [InlineData("""{"sourceUrl":"not a url"}""", "sourceUrl")]
    [InlineData("""{"verifiedOn":"yesterday"}""", "verifiedOn")]
    public async Task Put_InvalidBody_Returns400AtField(string json, string field)
    {
        var response = await _api.SendJsonTextAsync(HttpMethod.Put, Url(_alphaId, "DE"), json);

        (await AdminApiClient.ErrorsAsync(response)).Keys.ShouldBe([field]);
    }

    [Fact]
    public async Task Put_UnknownProvider_Returns404()
    {
        var response = await PutAsync(999_999, "DE", Body());

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Put_HiddenProvider_Returns201()
    {
        await _api.SendAsync(HttpMethod.Patch, AdminApiClient.Providers($"/{_betaId}/visibility"), new { isVisible = false });

        var response = await PutAsync(_betaId, "DE", Body());

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Delete_Existing_Returns204AndRemovesRow()
    {
        var response = await _api.DeleteAsync(Url(_alphaId, "US"));

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await CountAsync(_alphaId)).ShouldBe(0);
    }

    [Fact]
    public async Task Delete_CountryNotListed_Returns404()
    {
        var response = await _api.DeleteAsync(Url(_betaId, "US")); // Beta has no country rows; Alpha's US row stays

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await CountAsync(_alphaId)).ShouldBe(1);
    }

    [Fact]
    public async Task Delete_UnknownProvider_Returns404()
    {
        var response = await _api.DeleteAsync(Url(999_999, "US"));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static object Body() => new
    {
        coverage = "partner",
        legalEntityName = "Acme GmbH",
        sourceUrl = "https://alpha.example/de",
        verifiedOn = "2026-11-01",
    };

    private static string Url(int id, string code) => AdminApiClient.Providers($"/{id}/countries/{code}");

    private Task<HttpResponseMessage> PutAsync(int id, string code, object body) => _api.SendAsync(HttpMethod.Put, Url(id, code), body);

    private Task<int> CountAsync(int id) => _factory.QueryAsync(db => db.ProviderCountries.CountAsync(f => f.ProviderId == id));
}
