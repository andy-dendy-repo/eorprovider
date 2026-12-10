using System.Net;
using EorProvider.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin.ProviderVisibility;

/// <summary><c>PATCH /api/admin/providers/{id}/visibility</c>: hide and show a provider. Seed: <see cref="SiteSeed"/>.</summary>
public sealed class ProviderVisibilityEndpointTests : IAsyncLifetime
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
    public async Task Patch_False_HidesAndReturnsState()
    {
        var body = await AdminApiClient.JsonAsync(await _api.PatchAsync($"/{_alphaId}/visibility", new { isVisible = false }));

        body.GetProperty("id").GetInt32().ShouldBe(_alphaId);
        body.GetProperty("slug").GetString().ShouldBe("alpha-eor");
        body.GetProperty("isVisible").GetBoolean().ShouldBeFalse();
        var stored = await _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().AsNoTracking().SingleAsync(p => p.Id == _alphaId));
        stored.IsVisible.ShouldBeFalse();
        stored.UpdatedAt.ShouldBeGreaterThan(SiteSeed.AlphaUpdated);
    }

    [Fact]
    public async Task Patch_TrueAfterHide_ShowsAgain()
    {
        await _api.PatchAsync($"/{_alphaId}/visibility", new { isVisible = false });

        var body = await AdminApiClient.JsonAsync(await _api.PatchAsync($"/{_alphaId}/visibility", new { isVisible = true }));

        body.GetProperty("isVisible").GetBoolean().ShouldBeTrue();
        (await _factory.QueryAsync(db => db.Providers.AnyAsync(p => p.Id == _alphaId))).ShouldBeTrue();
    }

    [Fact]
    public async Task Patch_Unknown_Returns404() =>
        (await _api.PatchAsync("/999999/visibility", new { isVisible = false })).StatusCode.ShouldBe(HttpStatusCode.NotFound);

    [Fact]
    public async Task Patch_MissingIsVisible_Returns400AndKeepsVisible()
    {
        var errors = await AdminApiClient.ErrorsAsync(await _api.PatchAsync($"/{_alphaId}/visibility", new { }));

        errors.Keys.ShouldBe(["isVisible"]);
        (await _factory.QueryAsync(db => db.Providers.AnyAsync(p => p.Id == _alphaId))).ShouldBeTrue();
    }

    [Fact]
    public async Task Patch_NonBoolean_Returns400() =>
        (await _api.PatchAsync($"/{_alphaId}/visibility", """{"isVisible":"no"}""")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

    [Fact]
    public async Task Seed_IsVisibleFalse_PersistsFalse()
    {
        // HasDefaultValue(true) with a CLR default of false would silently store true; the sentinel keeps an explicit false.
        await _factory.SeedAsync(db => db.Providers.Add(new Provider { Name = "Hidden Co", Slug = "hidden-co", IsVisible = false }));

        (await _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().Where(p => p.Slug == "hidden-co").Select(p => p.IsVisible).SingleAsync()))
            .ShouldBeFalse();
    }

    [Fact]
    public async Task Seed_IsVisibleNotSet_PersistsTrue() =>
        (await _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().CountAsync(p => p.IsVisible))).ShouldBe(4);
}
