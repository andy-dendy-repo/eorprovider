using System.Net;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin.ProviderRatings;

/// <summary><c>/api/admin/providers/{id}/ratings[/{platform}]</c>: list, upsert by platform and delete (204). Seed: <see cref="SiteSeed"/> (no ratings).</summary>
public sealed class ProviderRatingsEndpointTests : IAsyncLifetime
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
    public async Task Get_NoRatings_ReturnsEmptyList() =>
        (await AdminApiClient.JsonAsync(await _api.GetAsync($"/{_alphaId}/ratings"))).GetArrayLength().ShouldBe(0);

    [Fact]
    public async Task Get_Unknown_Returns404() =>
        (await _api.GetAsync("/999999/ratings")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

    [Fact]
    public async Task Put_NewLowercasePlatform_AddsManualRowWithDefaults()
    {
        var body = await AdminApiClient.JsonAsync(await _api.PutAsync($"/{_alphaId}/ratings/g2", new { score = 4.5m }));

        body.GetProperty("platform").GetString().ShouldBe("G2");
        body.GetProperty("score").GetDecimal().ShouldBe(4.5m);
        body.GetProperty("scale").GetDecimal().ShouldBe(5m);
        body.GetProperty("reviewCount").GetInt32().ShouldBe(0);
        var stored = await _factory.QueryAsync(db => db.ProviderRatings.AsNoTracking().SingleAsync(r => r.ProviderId == _alphaId));
        stored.SourceItemId.ShouldBeNull();
        (await _factory.QueryAsync(db => db.Providers.Where(p => p.Id == _alphaId).Select(p => p.UpdatedAt).SingleAsync()))
            .ShouldBeGreaterThan(SiteSeed.AlphaUpdated);
    }

    [Fact]
    public async Task Put_Existing_UpdatesInPlace()
    {
        await _api.PutAsync($"/{_alphaId}/ratings/Trustpilot", new { score = 3m });

        await AdminApiClient.JsonAsync(await _api.PutAsync($"/{_alphaId}/ratings/Trustpilot", new { score = 8m, scale = 10m, reviewCount = 120 }));

        var stored = await _factory.QueryAsync(db => db.ProviderRatings.AsNoTracking().Where(r => r.ProviderId == _alphaId).ToListAsync());
        stored.Count.ShouldBe(1);
        stored[0].Score.ShouldBe(8m);
        stored[0].Scale.ShouldBe(10m);
        stored[0].ReviewCount.ShouldBe(120);
    }

    [Theory]
    [InlineData("""{"score":6}""", "score", "Must be between 0 and the scale.")]
    [InlineData("""{"score":-1}""", "score", "Must be between 0 and the scale.")]
    [InlineData("""{}""", "score", "Required.")]
    [InlineData("""{"score":0,"scale":0}""", "scale", "Must be greater than 0 and at most 100.")]
    [InlineData("""{"score":1,"reviewCount":-1}""", "reviewCount", "Must be between 0 and 2147483647.")]
    [InlineData("""{"score":1,"sourceUrl":"ftp://g2.example"}""", "sourceUrl", "Enter an absolute http:// or https:// URL.")]
    public async Task Put_Invalid_Returns400WithFieldError(string json, string field, string message)
    {
        var errors = await AdminApiClient.ErrorsAsync(await _api.PutAsync($"/{_alphaId}/ratings/G2", json));

        errors.Keys.ShouldBe([field]);
        errors[field].ShouldBe([message]);
        (await _factory.QueryAsync(db => db.ProviderRatings.CountAsync())).ShouldBe(0);
    }

    [Fact]
    public async Task Put_UnknownPlatform_Returns400AtPlatform() =>
        (await AdminApiClient.ErrorsAsync(await _api.PutAsync($"/{_alphaId}/ratings/Yelp", new { score = 4m }))).Keys.ShouldBe(["platform"]);

    [Fact]
    public async Task Put_UnknownProvider_Returns404() =>
        (await _api.PutAsync("/999999/ratings/G2", new { score = 4m })).StatusCode.ShouldBe(HttpStatusCode.NotFound);

    [Fact]
    public async Task Delete_Existing_Returns204()
    {
        await AdminApiClient.JsonAsync(await _api.PutAsync($"/{_alphaId}/ratings/Capterra", new { score = 4m }));

        (await _api.DeleteAsync($"/{_alphaId}/ratings/capterra")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await _factory.QueryAsync(db => db.ProviderRatings.CountAsync())).ShouldBe(0);
    }

    [Fact]
    public async Task Delete_Missing_Returns404() =>
        (await _api.DeleteAsync($"/{_alphaId}/ratings/G2")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
}
