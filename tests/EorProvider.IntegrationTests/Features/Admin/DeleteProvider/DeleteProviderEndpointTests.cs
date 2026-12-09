using System.Net;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin.DeleteProvider;

/// <summary><c>DELETE /api/admin/providers/{id}</c>, sharing the delete with the admin delete page. Seed: <see cref="SiteSeed"/>.</summary>
public sealed class DeleteProviderEndpointTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { ImportApiKey = AdminClient.Key };
    private AdminApiClient _api = null!;
    private int _alphaId;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        _alphaId = await _factory.QueryAsync(db => db.Providers.Where(p => p.Slug == "alpha-eor").Select(p => p.Id).SingleAsync());
        _api = new AdminApiClient(_factory);
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Delete_Known_Returns204AndRemovesProvider()
    {
        var response = await _api.DeleteAsync(AdminApiClient.Providers($"/{_alphaId}"));

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().AnyAsync(p => p.Id == _alphaId))).ShouldBeFalse();
    }

    [Fact]
    public async Task Delete_Known_CascadesFactsAndAliases()
    {
        await _api.DeleteAsync(AdminApiClient.Providers($"/{_alphaId}"));

        var remaining = await _factory.QueryAsync(async db =>
            await db.ProviderPrices.IgnoreQueryFilters().CountAsync(f => f.ProviderId == _alphaId)
            + await db.ProviderTerms.IgnoreQueryFilters().CountAsync(f => f.ProviderId == _alphaId)
            + await db.ProviderCountries.IgnoreQueryFilters().CountAsync(f => f.ProviderId == _alphaId)
            + await db.ProviderAliases.IgnoreQueryFilters().CountAsync(f => f.ProviderId == _alphaId));
        remaining.ShouldBe(0);
    }

    [Fact]
    public async Task Delete_HiddenProvider_Returns204()
    {
        await _api.SendAsync(HttpMethod.Patch, AdminApiClient.Providers($"/{_alphaId}/visibility"), new { isVisible = false });

        var response = await _api.DeleteAsync(AdminApiClient.Providers($"/{_alphaId}"));

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().AnyAsync(p => p.Id == _alphaId))).ShouldBeFalse();
    }

    [Fact]
    public async Task Delete_Unknown_Returns404()
    {
        var response = await _api.DeleteAsync(AdminApiClient.Providers("/999999"));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Delete_Twice_SecondReturns404()
    {
        await _api.DeleteAsync(AdminApiClient.Providers($"/{_alphaId}"));

        var response = await _api.DeleteAsync(AdminApiClient.Providers($"/{_alphaId}"));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Delete_Known_PublicPageIsGoneAtOnce()
    {
        var client = _factory.CreateClient();
        (await client.GetAsync(new Uri("/providers/alpha-eor", UriKind.Relative), TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.OK); // cached now

        await _api.DeleteAsync(AdminApiClient.Providers($"/{_alphaId}"));

        (await client.GetAsync(new Uri("/providers/alpha-eor", UriKind.Relative), TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
