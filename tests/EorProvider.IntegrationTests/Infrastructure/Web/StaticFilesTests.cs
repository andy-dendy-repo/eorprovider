using System.Net;

namespace EorProvider.IntegrationTests.Infrastructure.Web;

/// <summary>Static files: vendored libraries and versioned URLs are cached for a year; other files are not marked immutable.</summary>
public sealed class StaticFilesTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new();

    public ValueTask InitializeAsync()
    {
        _ = _factory.Server;
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Theory]
    [InlineData("/lib/bootstrap/5.3.9/bootstrap.min.css")]
    [InlineData("/css/site.css?v=abc123")]
    public async Task Get_LibOrVersionedFile_IsCachedImmutableForAYear(string url)
    {
        var response = await GetAsync(url);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var cache = response.Headers.CacheControl.ShouldNotBeNull();
        cache.Public.ShouldBeTrue();
        cache.MaxAge.ShouldBe(TimeSpan.FromDays(365));
        cache.Extensions.ShouldContain(e => e.Name == "immutable");
    }

    [Fact]
    public async Task Get_UnversionedFile_IsNotImmutable()
    {
        var response = await GetAsync("/css/site.css");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (response.Headers.CacheControl?.Extensions.Any(e => e.Name == "immutable") ?? false).ShouldBeFalse();
    }

    [Fact]
    public async Task Get_Page_ReferencesStylesheetWithVersion()
    {
        var html = await (await GetAsync("/about")).Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        html.ShouldContain("href=\"/css/site.css?v=");
    }

    private Task<HttpResponseMessage> GetAsync(string url) =>
        _factory.CreateClient().GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);
}
