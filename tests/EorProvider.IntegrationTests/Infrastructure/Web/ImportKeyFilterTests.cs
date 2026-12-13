using System.Net;
using System.Text;
using EorProvider.IntegrationTests.Features.Admin;
using Microsoft.EntityFrameworkCore;

namespace EorProvider.IntegrationTests.Infrastructure.Web;

/// <summary>
/// The access-key guard (<c>X-Import-Key</c> or <c>Authorization: Bearer</c>) on the admin API, the admin OpenAPI document and the import: 404 with no key configured,
/// 401 for a missing or wrong key (before any body is read), and <c>Cache-Control: no-store</c> on every guarded answer.
/// </summary>
public sealed class ImportKeyFilterTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new() { ImportApiKey = AdminClient.Key };

    public ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    /// <summary>Every guarded route (method, URL); ids need not exist: the guard answers before the handler.</summary>
    public static TheoryData<string, string> GuardedRoutes() => new()
    {
        { "GET", "/api/admin/providers" },
        { "POST", "/api/admin/providers" },
        { "GET", "/api/admin/providers/1" },
        { "PUT", "/api/admin/providers/1" },
        { "DELETE", "/api/admin/providers/1" },
        { "PATCH", "/api/admin/providers/1/visibility" },
        { "GET", "/api/admin/providers/1/services" },
        { "PUT", "/api/admin/providers/1/services" },
        { "GET", "/api/admin/providers/1/prices" },
        { "POST", "/api/admin/providers/1/prices" },
        { "PUT", "/api/admin/providers/1/prices/1" },
        { "DELETE", "/api/admin/providers/1/prices/1" },
        { "GET", "/api/admin/providers/1/countries" },
        { "PUT", "/api/admin/providers/1/countries/DE" },
        { "DELETE", "/api/admin/providers/1/countries/DE" },
        { "GET", "/api/admin/providers/1/terms" },
        { "PUT", "/api/admin/providers/1/terms/Deposit" },
        { "DELETE", "/api/admin/providers/1/terms/Deposit" },
        { "GET", "/api/admin/providers/1/ratings" },
        { "PUT", "/api/admin/providers/1/ratings/G2" },
        { "DELETE", "/api/admin/providers/1/ratings/G2" },
        { "GET", "/api/admin/providers/1/aliases" },
        { "POST", "/api/admin/providers/1/aliases" },
        { "DELETE", "/api/admin/providers/1/aliases/1" },
        { "GET", "/api/admin/openapi.json" },
        { "PUT", "/api/import/items" },
        { "POST", "/api/admin/mcp" },
    };

    [Theory]
    [MemberData(nameof(GuardedRoutes))]
    public async Task Request_MissingKey_Returns401NoStore(string method, string url)
    {
        var response = await SendAsync(_factory.CreateClient(), method, url);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.CacheControl?.NoStore.ShouldBe(true);
    }

    [Theory]
    [MemberData(nameof(GuardedRoutes))]
    public async Task Request_WrongKey_Returns401(string method, string url)
    {
        var response = await SendAsync(new AdminApiClient(_factory, "wrong-key").Http, method, url);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [MemberData(nameof(GuardedRoutes))]
    public async Task Request_NoKeyConfigured_Returns404NoStore(string method, string url)
    {
        await using var closed = new ApiFactory();

        var response = await SendAsync(new AdminApiClient(closed).Http, method, url);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Headers.CacheControl?.NoStore.ShouldBe(true);
    }

    [Fact]
    public async Task Get_RightKey_Returns200NoStore()
    {
        var response = await new AdminApiClient(_factory).GetAsync("");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl?.NoStore.ShouldBe(true);
    }

    [Theory]
    [InlineData("Bearer")]
    [InlineData("bearer")]
    public async Task Get_BearerKey_Returns200NoStore(string scheme)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", $"{scheme} {AdminClient.Key}");

        var response = await client.GetAsync(new Uri(AdminApiClient.Url(), UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl?.NoStore.ShouldBe(true);
    }

    [Theory]
    [MemberData(nameof(GuardedRoutes))]
    public async Task Request_WrongBearerKey_Returns401(string method, string url)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", "wrong-key");

        var response = await SendAsync(client, method, url);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [MemberData(nameof(GuardedRoutes))]
    public async Task Request_BearerKeyNoKeyConfigured_Returns404(string method, string url)
    {
        await using var closed = new ApiFactory();
        var client = closed.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", AdminClient.Key);

        var response = await SendAsync(client, method, url);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Get_BasicSchemeWithRightKey_Returns401()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Basic", AdminClient.Key);

        (await client.GetAsync(new Uri(AdminApiClient.Url(), UriKind.Relative), TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Get_KeyInOtherCase_Returns401() =>
        (await new AdminApiClient(_factory, AdminClient.Key.ToUpperInvariant()).GetAsync("")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

    [Fact]
    public async Task Post_MissingKeyAndInvalidBody_Returns401AndWritesNothing()
    {
        var response = await SendAsync(_factory.CreateClient(), "POST", AdminApiClient.Url(), "{ not json");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized); // the key check runs before the body is read
        (await _factory.QueryAsync(db => db.Providers.IgnoreQueryFilters().CountAsync())).ShouldBe(0);
    }

    [Fact]
    public async Task PutImport_MissingKeyAndInvalidBody_Returns401()
    {
        var response = await SendAsync(_factory.CreateClient(), "PUT", "/api/import/items", "{ not json");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Get_UnguardedPublicApi_HasNoNoStore()
    {
        // Control: the no-store header comes from the guard, not from every API response.
        var response = await _factory.CreateClient().GetAsync(new Uri("/api/providers", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (response.Headers.CacheControl?.NoStore ?? false).ShouldBeFalse();
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string method, string url, string body = "{}")
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), new Uri(url, UriKind.Relative));
        if (method is "POST" or "PUT" or "PATCH")
        {
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
