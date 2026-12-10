using System.Net;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin.DeleteProvider;

/// <summary><c>DELETE /api/admin/providers/{id}</c>: permanent delete with cascading facts (hidden providers too). Seed: <see cref="SiteSeed"/>.</summary>
public sealed class DeleteProviderEndpointTests : IAsyncLifetime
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
    public async Task Delete_Existing_Returns204AndCascadesFacts()
    {
        var response = await _api.DeleteAsync($"/{_alphaId}");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().AnyAsync(p => p.Id == _alphaId))).ShouldBeFalse();
        (await _factory.QueryAsync(db => db.ProviderPrices.IgnoreQueryFilters().CountAsync(p => p.ProviderId == _alphaId))).ShouldBe(0);
        (await _factory.QueryAsync(db => db.ProviderAliases.IgnoreQueryFilters().CountAsync(a => a.ProviderId == _alphaId))).ShouldBe(0);
    }

    [Fact]
    public async Task Delete_AfterPublicPageWasCached_PublicPageReturns404()
    {
        var client = _factory.CreateClient();
        (await client.GetAsync(new Uri("/providers/alpha-eor", UriKind.Relative), TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);

        await _api.DeleteAsync($"/{_alphaId}");

        (await client.GetAsync(new Uri("/providers/alpha-eor", UriKind.Relative), TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Delete_Hidden_Returns204()
    {
        await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == _alphaId).ExecuteUpdateAsync(s => s.SetProperty(p => p.IsVisible, false)));

        (await _api.DeleteAsync($"/{_alphaId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().CountAsync())).ShouldBe(3);
    }

    [Fact]
    public async Task Delete_Unknown_Returns404AndDeletesNothing()
    {
        (await _api.DeleteAsync("/999999")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().CountAsync())).ShouldBe(4);
    }
}
