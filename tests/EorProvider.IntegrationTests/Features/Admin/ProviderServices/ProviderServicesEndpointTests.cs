using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin.ProviderServices;

/// <summary><c>GET</c> and <c>PUT /api/admin/providers/{id}/services</c>: read and replace a provider's services. Seed: <see cref="SiteSeed"/>.</summary>
public sealed class ProviderServicesEndpointTests : IAsyncLifetime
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
    public async Task Get_Existing_ReturnsSlugs()
    {
        var body = await AdminApiClient.JsonAsync(await _api.GetAsync($"/{_alphaId}/services"));

        body.GetProperty("providerId").GetInt32().ShouldBe(_alphaId);
        Slugs(body).ShouldBe(["employer-of-record"]);
    }

    [Fact]
    public async Task Get_Unknown_Returns404() =>
        (await _api.GetAsync("/999999/services")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

    [Fact]
    public async Task Put_SlugsAndLegacyNames_ReplacesSetInDisplayOrderOnce()
    {
        var body = await AdminApiClient.JsonAsync(await _api.PutAsync(
            $"/{_alphaId}/services", Body("compliance", "GlobalPayroll", "global-payroll", " PEO ")));

        Slugs(body).ShouldBe(["global-payroll", "peo", "compliance"]);
        (await StoredAsync(_alphaId)).ShouldBe(["global-payroll", "peo", "compliance"]);
        (await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == _alphaId).Select(p => p.UpdatedAt).SingleAsync()))
            .ShouldBeGreaterThan(SiteSeed.AlphaUpdated);
    }

    [Fact]
    public async Task Put_EorAlias_StoresEmployerOfRecord() =>
        Slugs(await AdminApiClient.JsonAsync(await _api.PutAsync($"/{_alphaId}/services", Body("eor"))))
            .ShouldBe(["employer-of-record"]);

    [Fact]
    public async Task Put_Empty_RemovesAll()
    {
        await AdminApiClient.JsonAsync(await _api.PutAsync($"/{_alphaId}/services", Body()));

        (await StoredAsync(_alphaId)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Put_OtherProviders_KeepTheirServices()
    {
        await _api.PutAsync($"/{_alphaId}/services", Body());

        (await StoredAsync(await AdminApiClient.IdAsync(_factory, "beta-eor"))).ShouldBe(["employer-of-record"]);
    }

    [Fact]
    public async Task Put_UnknownSlug_Returns400AtIndexAndKeepsSet()
    {
        var errors = await AdminApiClient.ErrorsAsync(await _api.PutAsync($"/{_alphaId}/services", Body("peo", "payroll")));

        errors.Keys.ShouldBe(["services[1]"]);
        errors["services[1]"].Single().ShouldStartWith("Use one of: employer-of-record, ");
        (await StoredAsync(_alphaId)).ShouldBe(["employer-of-record"]);
    }

    [Fact]
    public async Task Put_MissingServices_Returns400() =>
        (await AdminApiClient.ErrorsAsync(await _api.PutAsync($"/{_alphaId}/services", new { }))).Keys.ShouldBe(["services"]);

    [Fact]
    public async Task Put_Unknown_Returns404() =>
        (await _api.PutAsync("/999999/services", Body("peo"))).StatusCode.ShouldBe(HttpStatusCode.NotFound);

    private static object Body(params string[] services) => new { services };

    private static List<string?> Slugs(JsonElement body) => [.. body.GetProperty("services").EnumerateArray().Select(s => s.GetString())];

    private Task<List<string>> StoredAsync(int providerId) =>
        _factory.QueryAsync(db => db.ProviderServices.IgnoreQueryFilters().Where(ps => ps.ProviderId == providerId)
            .OrderBy(ps => ps.Service!.SortOrder).Select(ps => ps.Service!.Slug).ToListAsync());
}
