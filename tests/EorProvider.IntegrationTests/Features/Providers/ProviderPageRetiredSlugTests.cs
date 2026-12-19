using System.Net;
using EorProvider.Api.Domain;

namespace EorProvider.IntegrationTests.Features.Providers;

/// <summary>
/// Retired provider slugs on <c>/providers/{slug}</c> redirect permanently; other unknown slugs and the JSON API stay 404.
/// Seed: <see cref="SiteSeed"/> (no provider uses the retired slug).
/// </summary>
public sealed class ProviderPageRetiredSlugTests : IAsyncLifetime
{
    private const string RetiredPath = "/providers/employer-of-record-netherlands";

    private readonly ApiFactory _factory = new();

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Theory]
    [InlineData(RetiredPath)]
    [InlineData("/providers/EMPLOYER-OF-RECORD-NETHERLANDS")]
    public async Task Get_RetiredSlug_Redirects301ToEmployerOfRecordServicePage(string url)
    {
        var response = await GetAsync(url);

        response.StatusCode.ShouldBe(HttpStatusCode.MovedPermanently);
        response.Headers.Location.ShouldBe(new Uri("/services/employer-of-record", UriKind.Relative));
    }

    [Fact]
    public async Task Get_RetiredSlugRequestedTwice_IsStill301()
    {
        (await GetAsync(RetiredPath)).StatusCode.ShouldBe(HttpStatusCode.MovedPermanently);

        var second = await GetAsync(RetiredPath);

        second.StatusCode.ShouldBe(HttpStatusCode.MovedPermanently);
        second.Headers.Location.ShouldBe(new Uri("/services/employer-of-record", UriKind.Relative));
    }

    [Fact]
    public async Task Get_OtherUnknownSlug_Returns404() =>
        (await GetAsync("/providers/employer-of-record-germany")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

    [Fact]
    public async Task GetApi_RetiredSlug_Returns404() =>
        (await GetAsync("/api/providers/employer-of-record-netherlands")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

    [Fact]
    public async Task Get_ProviderWithRetiredSlugExists_ServesItsPage()
    {
        await using var factory = new ApiFactory();
        _ = factory.Server;
        await factory.SeedAsync(db => db.Providers.Add(new Provider
        {
            Name = "Netherlands EOR",
            Slug = "employer-of-record-netherlands",
            UpdatedAt = SiteSeed.AlphaUpdated,
        }));

        var response = await factory.CreateClient(new() { AllowAutoRedirect = false })
            .GetAsync(new Uri(RetiredPath, UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("Netherlands EOR</h1>");
    }

    private Task<HttpResponseMessage> GetAsync(string url) =>
        _factory.CreateClient(new() { AllowAutoRedirect = false }).GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);
}
