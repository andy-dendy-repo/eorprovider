using System.Net;
using EorProvider.Api.Features.Admin.EditProvider;
using EorProvider.Api.Features.Admin.ListProviders;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin.SetProviderVisibility;

/// <summary><c>PATCH /api/admin/providers/{id}/visibility</c>. Seed: <see cref="SiteSeed"/>.</summary>
public sealed class SetProviderVisibilityEndpointTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { ImportApiKey = AdminClient.Key };
    private AdminApiClient _api = null!;
    private int _betaId;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        _betaId = await _factory.QueryAsync(db => db.Providers.Where(p => p.Slug == "beta-eor").Select(p => p.Id).SingleAsync());
        _api = new AdminApiClient(_factory);
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Patch_False_Returns204AndHidesProvider()
    {
        var response = await PatchAsync(_betaId, new { isVisible = false });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await IsVisibleAsync(_betaId)).ShouldBeFalse();
    }

    [Fact]
    public async Task Patch_TrueAfterFalse_ShowsProviderAgain()
    {
        await PatchAsync(_betaId, new { isVisible = false });

        var response = await PatchAsync(_betaId, new { isVisible = true });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await IsVisibleAsync(_betaId)).ShouldBeTrue();
    }

    [Fact]
    public async Task Patch_Hide_UpdatesUpdatedAt()
    {
        await PatchAsync(_betaId, new { isVisible = false });

        var updated = await _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().Where(p => p.Id == _betaId).Select(p => p.UpdatedAt).SingleAsync());
        updated.ShouldBeGreaterThan(SiteSeed.BetaUpdated);
    }

    [Fact]
    public async Task Patch_UnknownId_Returns404()
    {
        var response = await PatchAsync(999_999, new { isVisible = false });

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Patch_MissingIsVisible_Returns400()
    {
        var response = await PatchAsync(_betaId, new { });

        (await AdminApiClient.ErrorsAsync(response)).Keys.ShouldBe(["isVisible"]);
        (await IsVisibleAsync(_betaId)).ShouldBeTrue();
    }

    [Fact]
    public async Task Patch_NotABoolean_Returns400()
    {
        var response = await _api.SendJsonTextAsync(HttpMethod.Patch, Url(_betaId), """{"isVisible":"no"}""");

        (await AdminApiClient.ErrorsAsync(response)).Keys.ShouldBe(["isVisible"]);
    }

    [Fact]
    public async Task Patch_MalformedJson_Returns400()
    {
        var response = await _api.SendJsonTextAsync(HttpMethod.Patch, Url(_betaId), "{ \"isVisible\": ");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Patch_WrongContentType_Returns400WithBodyError()
    {
        using var content = new StringContent("isVisible=false", System.Text.Encoding.UTF8, "text/plain");

        var response = await _api.SendRawAsync(HttpMethod.Patch, Url(_betaId), content);

        (await AdminApiClient.ErrorsAsync(response)).Keys.ShouldBe(["body"]);
    }

    [Fact]
    public async Task AdminList_HiddenProvider_IsListedWithIsVisibleFalse()
    {
        await PatchAsync(_betaId, new { isVisible = false });

        var list = await AdminApiClient.ReadAsync<AdminProviderListResponse>(await _api.GetAsync(AdminApiClient.Providers()));

        list.Total.ShouldBe(4);
        list.Items.Single(p => p.Id == _betaId).IsVisible.ShouldBeFalse();
        list.Items.Where(p => p.Id != _betaId).ShouldAllBe(p => p.IsVisible);
    }

    [Fact]
    public async Task AdminGet_HiddenProvider_Returns200WithIsVisibleFalse()
    {
        await PatchAsync(_betaId, new { isVisible = false });

        var details = await AdminApiClient.ReadAsync<AdminProviderDetails>(await _api.GetAsync(AdminApiClient.Providers($"/{_betaId}")));

        details.Slug.ShouldBe("beta-eor");
        details.IsVisible.ShouldBeFalse();
    }

    private static string Url(int id) => AdminApiClient.Providers($"/{id}/visibility");

    private Task<HttpResponseMessage> PatchAsync(int id, object body) => _api.SendAsync(HttpMethod.Patch, Url(id), body);

    private Task<bool> IsVisibleAsync(int id) =>
        _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().Where(p => p.Id == id).Select(p => p.IsVisible).SingleAsync());
}
