using System.Net;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin.ProviderAliases;

/// <summary>
/// <c>/api/admin/providers/{id}/aliases[/{aliasId}]</c>: list, add (201, normalized, unique across providers) and delete (204).
/// Seed: <see cref="SiteSeed"/> (Alpha has the alias "alpha global").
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
        _alphaId = await AdminApiClient.IdAsync(_factory, "alpha-eor");
        _betaId = await AdminApiClient.IdAsync(_factory, "beta-eor");
        _alphaAliasId = await _factory.QueryAsync(db => db.ProviderAliases.Where(a => a.ProviderId == _alphaId).Select(a => a.Id).SingleAsync());
        _api = new AdminApiClient(_factory);
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Get_Existing_ListsAliases()
    {
        var row = (await AdminApiClient.JsonAsync(await _api.GetAsync($"/{_alphaId}/aliases"))).EnumerateArray().Single();

        row.GetProperty("id").GetInt32().ShouldBe(_alphaAliasId);
        row.GetProperty("alias").GetString().ShouldBe("alpha global");
    }

    [Fact]
    public async Task Get_Unknown_Returns404() =>
        (await _api.GetAsync("/999999/aliases")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

    [Fact]
    public async Task Post_Valid_Returns201WithLocationAndNormalizedAlias()
    {
        var response = await _api.PostAsync($"/{_betaId}/aliases", new { alias = "  Beta   Global HQ " });

        var body = await AdminApiClient.JsonAsync(response, HttpStatusCode.Created);
        var id = body.GetProperty("id").GetInt32();
        body.GetProperty("alias").GetString().ShouldBe("beta global hq");
        response.Headers.Location!.OriginalString.ShouldBe($"/api/admin/providers/{_betaId}/aliases/{id}");
        (await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == _betaId).Select(p => p.UpdatedAt).SingleAsync()))
            .ShouldBeGreaterThan(SiteSeed.BetaUpdated);
    }

    [Theory]
    [InlineData("ALPHA  global", "Another provider already has this alias.")]
    [InlineData("", "Required.")]
    [InlineData("   ", "Required.")]
    public async Task Post_Invalid_Returns400AtAlias(string alias, string message)
    {
        var errors = await AdminApiClient.ErrorsAsync(await _api.PostAsync($"/{_betaId}/aliases", new { alias }));

        errors.Keys.ShouldBe(["alias"]);
        errors["alias"].ShouldBe([message]);
    }

    [Fact]
    public async Task Post_OwnAliasAgain_Returns400() =>
        (await AdminApiClient.ErrorsAsync(await _api.PostAsync($"/{_alphaId}/aliases", new { alias = "Alpha Global" })))["alias"]
            .ShouldBe(["This provider already has this alias."]);

    [Fact]
    public async Task Post_AliasOfHiddenProvider_IsTaken()
    {
        await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == _alphaId).ExecuteUpdateAsync(s => s.SetProperty(p => p.IsVisible, false)));

        (await AdminApiClient.ErrorsAsync(await _api.PostAsync($"/{_betaId}/aliases", new { alias = "alpha global" }))).Keys.ShouldBe(["alias"]);
    }

    [Fact]
    public async Task Post_UnknownProvider_Returns404() =>
        (await _api.PostAsync("/999999/aliases", new { alias = "x" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);

    [Fact]
    public async Task Delete_Existing_Returns204()
    {
        (await _api.DeleteAsync($"/{_alphaId}/aliases/{_alphaAliasId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await _factory.QueryAsync(db => db.ProviderAliases.AnyAsync(a => a.Id == _alphaAliasId))).ShouldBeFalse();
    }

    [Fact]
    public async Task Delete_AliasOfAnotherProvider_Returns404AndKeepsIt()
    {
        (await _api.DeleteAsync($"/{_betaId}/aliases/{_alphaAliasId}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await _factory.QueryAsync(db => db.ProviderAliases.AnyAsync(a => a.Id == _alphaAliasId))).ShouldBeTrue();
    }
}
