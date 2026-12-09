using System.Net;
using EorProvider.Api.Features.Admin.ProviderRatings;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin.ProviderRatings;

/// <summary><c>PUT/DELETE /api/admin/providers/{id}/ratings/{platform}</c>. Seed: <see cref="SiteSeed"/> (no ratings).</summary>
public sealed class ProviderRatingsEndpointTests : IAsyncLifetime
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
    public async Task Put_NewPlatform_Returns201WithRowAndLocation()
    {
        var response = await PutAsync("g2", new { score = 4.6m, scale = 5m, reviewCount = 320, sourceUrl = "https://g2.example/alpha", verifiedOn = "2026-11-01" });

        var row = await AdminApiClient.ReadAsync<ProviderRatingRow>(response, HttpStatusCode.Created);
        (row.Platform, row.Score, row.Scale, row.ReviewCount, row.SourceUrl, row.VerifiedOn, row.Manual)
            .ShouldBe(("g2", 4.6m, 5m, 320, "https://g2.example/alpha", new DateOnly(2026, 11, 1), true));
        response.Headers.Location.ShouldNotBeNull().OriginalString.ShouldBe($"/api/admin/providers/{_alphaId}/ratings/g2");
    }

    [Fact]
    public async Task Put_SamePlatformAgain_Returns200AndReplaces()
    {
        await PutAsync("trustpilot", new { score = 4.0m });

        var response = await PutAsync("trustpilot", new { score = 3.5m, reviewCount = 10 });

        var row = await AdminApiClient.ReadAsync<ProviderRatingRow>(response);
        (row.Score, row.ReviewCount).ShouldBe((3.5m, 10));
        (await CountAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task Put_OnlyScore_DefaultsScaleAndReviewCount()
    {
        var response = await PutAsync("capterra", new { score = 4.2m });

        var row = await AdminApiClient.ReadAsync<ProviderRatingRow>(response, HttpStatusCode.Created);
        (row.Scale, row.ReviewCount).ShouldBe((5m, 0));
    }

    [Fact]
    public async Task Put_UnknownPlatform_Returns400AtPlatform()
    {
        var response = await PutAsync("yelp", new { score = 4.2m });

        (await AdminApiClient.ErrorsAsync(response)).Keys.ShouldBe(["platform"]);
    }

    [Theory]
    [InlineData("""{}""", "score")]
    [InlineData("""{"score":6}""", "score")]
    [InlineData("""{"score":-1}""", "score")]
    [InlineData("""{"score":4,"scale":0}""", "scale")]
    [InlineData("""{"score":4,"scale":101}""", "scale")]
    [InlineData("""{"score":4,"reviewCount":-5}""", "reviewCount")]
    [InlineData("""{"score":4,"sourceUrl":"g2.example"}""", "sourceUrl")]
    [InlineData("""{"score":"high"}""", "score")]
    public async Task Put_InvalidBody_Returns400AtField(string json, string field)
    {
        var response = await _api.SendJsonTextAsync(HttpMethod.Put, Url(_alphaId, "g2"), json);

        (await AdminApiClient.ErrorsAsync(response)).Keys.ShouldContain(field);
    }

    [Fact]
    public async Task Put_UnknownProvider_Returns404()
    {
        var response = await _api.SendAsync(HttpMethod.Put, Url(999_999, "g2"), new { score = 4m });

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Delete_Existing_Returns204AndRemovesRow()
    {
        await PutAsync("g2", new { score = 4m });

        var response = await _api.DeleteAsync(Url(_alphaId, "g2"));

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await CountAsync()).ShouldBe(0);
    }

    [Theory]
    [InlineData("g2")]
    [InlineData("yelp")]
    public async Task Delete_NotStoredOrUnknownPlatform_Returns404(string platform)
    {
        var response = await _api.DeleteAsync(Url(_alphaId, platform));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static string Url(int id, string platform) => AdminApiClient.Providers($"/{id}/ratings/{platform}");

    private Task<HttpResponseMessage> PutAsync(string platform, object body) => _api.SendAsync(HttpMethod.Put, Url(_alphaId, platform), body);

    private Task<int> CountAsync() => _factory.QueryAsync(db => db.ProviderRatings.CountAsync(f => f.ProviderId == _alphaId));
}
