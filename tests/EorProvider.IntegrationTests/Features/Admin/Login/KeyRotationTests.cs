using System.Net;

namespace EorProvider.IntegrationTests.Features.Admin.Login;

/// <summary>
/// The admin cookie carries a fingerprint of the access key: a cookie issued under one key is rejected once the key changes.
/// Two app instances share data protection keys (<c>DataProtection:KeysPath</c>), like two deploys of the droplet, so the
/// cookie itself stays readable and only the key check can reject it.
/// </summary>
public sealed class KeyRotationTests : IAsyncLifetime
{
    private readonly string _keysPath = Path.Combine(Path.GetTempPath(), $"eorprovider-test-keys-{Guid.NewGuid():N}");
    private readonly List<ApiFactory> _factories = [];

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        foreach (var factory in _factories)
        {
            await factory.DisposeAsync();
        }

        if (Directory.Exists(_keysPath))
        {
            Directory.Delete(_keysPath, recursive: true);
        }
    }

    [Fact]
    public async Task Get_CookieFromInstanceWithSameKey_Returns200()
    {
        var cookie = await LoginAndGetCookieAsync(Factory(AdminClient.Key));

        var response = await GetHomeWithCookieAsync(Factory(AdminClient.Key), cookie);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Get_CookieAfterKeyRotation_RedirectsToLoginAndClearsCookie()
    {
        var cookie = await LoginAndGetCookieAsync(Factory(AdminClient.Key));

        var response = await GetHomeWithCookieAsync(Factory("rotated-admin-key"), cookie);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldStartWith($"/{AdminClient.Path}/login?ReturnUrl=", Case.Sensitive);
        response.Headers.TryGetValues("Set-Cookie", out var cookies).ShouldBeTrue("rejected cookie is not cleared");
        cookies!.ShouldContain(c => c.StartsWith("eorprovider_admin=;", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Get_CookieAfterKeyRemoved_DoesNotOpenAdmin()
    {
        var cookie = await LoginAndGetCookieAsync(Factory(AdminClient.Key));

        var response = await GetHomeWithCookieAsync(Factory(key: null), cookie);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        AdminClient.Location(response).ShouldStartWith($"/{AdminClient.Path}/login", Case.Sensitive);
    }

    private ApiFactory Factory(string? key)
    {
        var factory = new ApiFactory { AdminPath = AdminClient.Path, ImportApiKey = key, DataProtectionKeysPath = _keysPath };
        _factories.Add(factory);
        return factory;
    }

    private static async Task<string> LoginAndGetCookieAsync(ApiFactory factory)
    {
        var response = await new AdminClient(factory).LoginAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.TryGetValues("Set-Cookie", out var cookies).ShouldBeTrue();
        var setCookie = cookies!.Single(c => c.StartsWith("eorprovider_admin=", StringComparison.Ordinal));
        return setCookie[..setCookie.IndexOf(';', StringComparison.Ordinal)];
    }

    /// <summary>Sends the cookie by hand, so the second instance gets exactly what the browser kept.</summary>
    private static async Task<HttpResponseMessage> GetHomeWithCookieAsync(ApiFactory factory, string cookie)
    {
        var client = new AdminClient(factory);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(client.Url(), UriKind.Relative));
        request.Headers.Add("Cookie", cookie);
        return await client.Http.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
