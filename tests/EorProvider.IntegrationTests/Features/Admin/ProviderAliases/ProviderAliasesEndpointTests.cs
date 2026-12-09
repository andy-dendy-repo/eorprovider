using System.Net;
using EorProvider.Api.Features.Admin.ProviderAliases;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin.ProviderAliases;

/// <summary>
/// <c>POST /api/admin/providers/{id}/aliases</c> and <c>DELETE .../aliases/{aliasId}</c>. Seed: <see cref="SiteSeed"/> (Alpha has
/// alias "alpha global").
/// </summary>
public sealed class ProviderAliasesEndpointTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { ImportApiKey = AdminClient.Key };
    private AdminApiClient _api = null!;
    private int _alphaId;
    private int _betaId;
    private int _alphaAliasId;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        _alphaId = await _factory.QueryAsync(db => db.Providers.Where(p => p.Slug == "alpha-eor").Select(p => p.Id).SingleAsync());
        _betaId = await _factory.QueryAsync(db => db.Providers.Where(p => p.Slug == "beta-eor").Select(p => p.Id).SingleAsync());
        _alphaAliasId = await _factory.QueryAsync(db => db.ProviderAliases.Where(a => a.ProviderId == _alphaId).Select(a => a.Id).SingleAsync());
        _api = new AdminApiClient(_factory);
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Post_New_Returns201WithRowAndLocation()
    {
        var response = await PostAsync(_betaId, "beta inc");

        var row = await AdminApiClient.ReadAsync<ProviderAliasRow>(response, HttpStatusCode.Created);
        row.Alias.ShouldBe("beta inc");
        response.Headers.Location.ShouldNotBeNull().OriginalString.ShouldBe($"/api/admin/providers/{_betaId}/aliases/{row.Id}");
    }

    [Fact]
    public async Task Post_MixedCaseAndSpaces_IsNormalized()
    {
        var response = await PostAsync(_betaId, "  Beta \t  Global   INC ");

        (await AdminApiClient.ReadAsync<ProviderAliasRow>(response, HttpStatusCode.Created)).Alias.ShouldBe("beta global inc");
    }

    [Fact]
    public async Task Post_AliasOfOtherProvider_Returns409()
    {
        var response = await PostAsync(_betaId, "Alpha  Global");

        var errors = await AdminApiClient.ErrorsAsync(response, HttpStatusCode.Conflict);
        errors["alias"].ShouldHaveSingleItem().ShouldContain($"Provider {_alphaId}", Case.Sensitive);
    }

    [Fact]
    public async Task Post_OwnExistingAlias_Returns409()
    {
        var response = await PostAsync(_alphaId, "ALPHA GLOBAL");

        (await AdminApiClient.ErrorsAsync(response, HttpStatusCode.Conflict)).Keys.ShouldBe(["alias"]);
        (await _factory.QueryAsync(db => db.ProviderAliases.CountAsync(a => a.ProviderId == _alphaId))).ShouldBe(1);
    }

    [Fact]
    public async Task Post_AliasOfHiddenProvider_Returns409()
    {
        await _api.SendAsync(HttpMethod.Patch, AdminApiClient.Providers($"/{_alphaId}/visibility"), new { isVisible = false });

        var response = await PostAsync(_betaId, "alpha global");

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Theory]
    [InlineData("""{}""")]
    [InlineData("""{"alias":"   "}""")]
    public async Task Post_EmptyAlias_Returns400(string json)
    {
        var response = await _api.SendJsonTextAsync(HttpMethod.Post, Url(_betaId), json);

        (await AdminApiClient.ErrorsAsync(response)).Keys.ShouldBe(["alias"]);
    }

    [Fact]
    public async Task Post_TooLongAlias_Returns400()
    {
        var response = await PostAsync(_betaId, new string('a', 500));

        (await AdminApiClient.ErrorsAsync(response)).Keys.ShouldBe(["alias"]);
    }

    [Fact]
    public async Task Post_UnknownProvider_Returns404()
    {
        var response = await PostAsync(999_999, "nobody");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Delete_Own_Returns204AndRemovesAlias()
    {
        var response = await _api.DeleteAsync(Url(_alphaId, _alphaAliasId));

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _factory.QueryAsync(db => db.ProviderAliases.AnyAsync(a => a.Id == _alphaAliasId))).ShouldBeFalse();
    }

    [Fact]
    public async Task Delete_OtherProvidersAlias_Returns404AndKeepsIt()
    {
        var response = await _api.DeleteAsync(Url(_betaId, _alphaAliasId));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _factory.QueryAsync(db => db.ProviderAliases.AnyAsync(a => a.Id == _alphaAliasId))).ShouldBeTrue();
    }

    [Fact]
    public async Task Delete_UnknownAlias_Returns404()
    {
        var response = await _api.DeleteAsync(Url(_alphaId, 999_999));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static string Url(int id) => AdminApiClient.Providers($"/{id}/aliases");

    private static string Url(int id, int aliasId) => AdminApiClient.Providers($"/{id}/aliases/{aliasId}");

    private Task<HttpResponseMessage> PostAsync(int id, string alias) => _api.SendAsync(HttpMethod.Post, Url(id), new { alias });
}
