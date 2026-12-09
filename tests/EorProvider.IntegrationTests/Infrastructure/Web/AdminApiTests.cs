using System.Net;
using EorProvider.IntegrationTests.Features.Admin;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Infrastructure.Web;

/// <summary>
/// The shared admin API plumbing (<c>AdminApi</c>): <c>X-Import-Key</c> on every <c>/api/admin/*</c> endpoint (404 while no key is
/// configured, 401 when missing or wrong, checked before the body is read), and <c>no-store</c> / <c>noindex</c> headers.
/// </summary>
public sealed class AdminApiTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { ImportApiKey = AdminClient.Key };

    /// <summary>Every admin API route (method, URL); ids need not exist since the key check runs first.</summary>
    public static TheoryData<string, string> Endpoints() => new()
    {
        { "GET", "/api/admin/providers" },
        { "GET", "/api/admin/providers/1" },
        { "POST", "/api/admin/providers" },
        { "PUT", "/api/admin/providers/1" },
        { "DELETE", "/api/admin/providers/1" },
        { "PATCH", "/api/admin/providers/1/visibility" },
        { "PUT", "/api/admin/providers/1/countries/DE" },
        { "DELETE", "/api/admin/providers/1/countries/DE" },
        { "PUT", "/api/admin/providers/1/terms/deposit" },
        { "DELETE", "/api/admin/providers/1/terms/deposit" },
        { "PUT", "/api/admin/providers/1/ratings/g2" },
        { "DELETE", "/api/admin/providers/1/ratings/g2" },
        { "POST", "/api/admin/providers/1/prices" },
        { "PUT", "/api/admin/providers/1/prices/1" },
        { "DELETE", "/api/admin/providers/1/prices/1" },
        { "POST", "/api/admin/providers/1/aliases" },
        { "DELETE", "/api/admin/providers/1/aliases/1" },
        { "GET", "/api/admin/openapi.json" },
    };

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task Request_NoKeyConfigured_Returns404(string method, string url)
    {
        await using var closed = new ApiFactory();

        var response = await SendAsync(new AdminApiClient(closed), method, url);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task Request_MissingKey_Returns401(string method, string url)
    {
        var response = await SendAsync(new AdminApiClient(_factory, key: null), method, url);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task Request_WrongKey_Returns401(string method, string url)
    {
        var response = await SendAsync(new AdminApiClient(_factory, key: "wrong-key"), method, url);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Patch_WrongKeyAndInvalidJson_Returns401()
    {
        var response = await new AdminApiClient(_factory, key: "wrong-key")
            .SendJsonTextAsync(HttpMethod.Patch, AdminApiClient.Providers("/1/visibility"), "{ \"isVisible\": ");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized); // the key check runs before the body is read
    }

    [Fact]
    public async Task Post_MissingKeyAndWrongContentType_Returns401()
    {
        using var content = new StringContent("name=Acme", System.Text.Encoding.UTF8, "text/plain");

        var response = await new AdminApiClient(_factory, key: null).SendRawAsync(HttpMethod.Post, AdminApiClient.Providers(), content);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Delete_WrongKey_DeletesNothing()
    {
        var id = await _factory.QueryAsync(db => db.Providers.Where(p => p.Slug == "beta-eor").Select(p => p.Id).SingleAsync());

        await new AdminApiClient(_factory, key: "wrong-key").DeleteAsync(AdminApiClient.Providers($"/{id}"));

        (await _factory.QueryAsync(db => db.Providers.AnyAsync(p => p.Id == id))).ShouldBeTrue();
    }

    [Fact]
    public async Task Get_RightKey_Returns200()
    {
        var response = await new AdminApiClient(_factory).GetAsync(AdminApiClient.Providers());

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Get_RightKey_IsNoStoreAndNoIndex()
    {
        var response = await new AdminApiClient(_factory).GetAsync(AdminApiClient.Providers());

        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        response.Headers.GetValues("X-Robots-Tag").ShouldBe(["noindex, nofollow"]);
    }

    [Fact]
    public async Task Get_WrongKey_IsNoStoreAndNoIndex()
    {
        var response = await new AdminApiClient(_factory, key: "wrong-key").GetAsync(AdminApiClient.Providers());

        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        response.Headers.GetValues("X-Robots-Tag").ShouldBe(["noindex, nofollow"]);
    }

    [Fact]
    public async Task Patch_RightKeyAndValidBody_IsNoStore()
    {
        var id = await _factory.QueryAsync(db => db.Providers.Where(p => p.Slug == "beta-eor").Select(p => p.Id).SingleAsync());

        var response = await new AdminApiClient(_factory).SendAsync(HttpMethod.Patch, AdminApiClient.Providers($"/{id}/visibility"), new { isVisible = true });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
    }

    private static async Task<HttpResponseMessage> SendAsync(AdminApiClient client, string method, string url)
    {
        if (method is "GET" or "DELETE")
        {
            using var request = new HttpRequestMessage(new HttpMethod(method), new Uri(url, UriKind.Relative));
            return await client.Http.SendAsync(request, TestContext.Current.CancellationToken);
        }

        return await client.SendAsync(new HttpMethod(method), url, new { });
    }
}
