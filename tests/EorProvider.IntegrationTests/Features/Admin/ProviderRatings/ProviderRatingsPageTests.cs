using System.Net;
using EorProvider.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Features.Admin.ProviderRatings;

/// <summary>Ratings tab <c>/{Admin:Path}/providers/{id}/ratings</c>: list, upsert (posted <c>platform</c>), delete. Seed: <see cref="SiteSeed"/> plus a G2 rating on Alpha.</summary>
public sealed class ProviderRatingsPageTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { AdminPath = AdminClient.Path, ImportApiKey = AdminClient.Key };
    private AdminClient _admin = null!;
    private int _alphaId;

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
        _alphaId = await AdminApiClient.IdAsync(_factory, "alpha-eor");
        await _factory.SeedAsync(db => db.ProviderRatings.Add(new ProviderRating
        {
            ProviderId = _alphaId,
            Platform = RatingPlatform.G2,
            Score = 4.4m,
            Scale = 5,
            ReviewCount = 321,
        }));
        _admin = await new AdminClient(_factory).SignedInAsync();
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    private string TabUrl => _admin.Url($"providers/{_alphaId}/ratings");

    [Fact]
    public async Task Get_ListsRatings()
    {
        var html = await _admin.ReadAsync(TabUrl);

        html.ShouldContain("321");
        html.ShouldContain($"action=\"{TabUrl}?handler=delete&platform=G2\"", Case.Sensitive);
    }

    [Fact]
    public async Task PostUpsert_Existing_UpdatesAndRedirectsWithNotice()
    {
        var response = await _admin.PostFormAsync($"{TabUrl}?handler=upsert", Rating("G2", "4.8"), TabUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldBe(TabUrl + "?notice=saved");
        var stored = await _factory.QueryAsync(db => db.ProviderRatings.AsNoTracking().SingleAsync(r => r.ProviderId == _alphaId));
        stored.Score.ShouldBe(4.8m);
        stored.ReviewCount.ShouldBe(400);
    }

    [Fact]
    public async Task PostUpsert_ScoreAboveScale_Returns400WithPostedValues()
    {
        var response = await _admin.PostFormAsync($"{TabUrl}?handler=upsert", Rating("Trustpilot", "7"), TabUrl);

        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, html);
        html.ShouldContain("Must be between 0 and the scale.");
        html.ShouldContain("value=\"7\"", Case.Sensitive);
        (await _factory.QueryAsync(db => db.ProviderRatings.CountAsync())).ShouldBe(1);
    }

    [Fact]
    public async Task PostDelete_Existing_DeletesAndRedirects()
    {
        var response = await _admin.PostFormAsync($"{TabUrl}?handler=delete&platform=G2", [], TabUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldBe(TabUrl + "?notice=deleted");
        (await _factory.QueryAsync(db => db.ProviderRatings.CountAsync())).ShouldBe(0);
    }

    private static List<KeyValuePair<string, string>> Rating(string platform, string score) =>
    [
        new("platform", platform),
        new("Input.Score", score),
        new("Input.Scale", "5"),
        new("Input.ReviewCount", "400"),
        new("Input.SourceUrl", "https://g2.example/alpha"),
        new("Input.VerifiedOn", "2026-12-01"),
    ];
}
