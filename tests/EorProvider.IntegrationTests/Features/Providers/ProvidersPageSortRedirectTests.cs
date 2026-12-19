using System.Net;

namespace EorProvider.IntegrationTests.Features.Providers;

/// <summary>
/// Old listing URLs with a <c>sort</c> key on <c>/</c> redirect permanently: to the service page when the only other key is one
/// <c>service</c> with a page, otherwise to the same query without <c>sort</c>. Seed: <see cref="SiteSeed"/>.
/// </summary>
public sealed class ProvidersPageSortRedirectTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new();

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Theory]
    [InlineData("/?sort=price", "/")]
    [InlineData("/?sort=", "/")]
    [InlineData("/?sort=bogus", "/")]
    [InlineData("/?sort=name&pageSize=2", "/?pageSize=2")]
    [InlineData("/?service=employer-of-record&sort=countries", "/services/employer-of-record")]
    [InlineData("/?service=eor&sort=founded", "/services/employer-of-record")]
    [InlineData("/?sort=name&service=peo", "/services/peo")]
    [InlineData("/?country=DE&sort=price&country=FR", "/?country=DE&country=FR")]
    [InlineData("/?service=peo&q=x&sort=a", "/?service=peo&q=x")]
    [InlineData("/?service=hris&sort=price", "/?service=hris")]
    [InlineData("/?service=peo&service=eor&sort=price", "/?service=peo&service=eor")]
    public async Task Get_SortQuery_Redirects301(string url, string location)
    {
        var response = await GetAsync(url);

        response.StatusCode.ShouldBe(HttpStatusCode.MovedPermanently);
        response.Headers.Location.ShouldBe(new Uri(location, UriKind.Relative));
    }

    [Fact]
    public async Task Get_SortQueryRequestedTwice_IsStill301()
    {
        (await GetAsync("/?sort=price")).StatusCode.ShouldBe(HttpStatusCode.MovedPermanently);

        var second = await GetAsync("/?sort=price");

        second.StatusCode.ShouldBe(HttpStatusCode.MovedPermanently);
        second.Headers.Location.ShouldBe(new Uri("/", UriKind.Relative));
    }

    [Fact]
    public async Task Get_ServiceWithoutSort_Returns200() =>
        (await GetAsync("/?service=peo")).StatusCode.ShouldBe(HttpStatusCode.OK);

    [Fact]
    public async Task Get_NoQuery_Returns200() =>
        (await GetAsync("/")).StatusCode.ShouldBe(HttpStatusCode.OK);

    private Task<HttpResponseMessage> GetAsync(string url) =>
        _factory.CreateClient(new() { AllowAutoRedirect = false }).GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);
}
