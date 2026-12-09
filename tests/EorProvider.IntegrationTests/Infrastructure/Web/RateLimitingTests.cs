using System.Net;
using System.Text;

namespace EorProvider.IntegrationTests.Infrastructure.Web;

/// <summary>
/// The "public-api" policy: a fixed window of <c>RateLimit:PermitPerMinute</c> requests per client IP
/// (CF-Connecting-IP when it parses, else the remote address) on the public API only. Seed: <see cref="SiteSeed"/>.
/// </summary>
public sealed class RateLimitingTests : IAsyncLifetime
{
    private const int Limit = 2;
    private const string ClientIpHeader = "CF-Connecting-IP";

    private readonly ApiFactory _factory = new() { RateLimitPermitPerMinute = Limit };

    public async ValueTask InitializeAsync()
    {
        _ = _factory.Server; // starts the app, which migrates the database
        await _factory.SeedAsync(SiteSeed.Providers);
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Theory]
    [InlineData("/api/providers")]
    [InlineData("/api/providers/alpha-eor")]
    [InlineData("/api/providers/no-such-provider")]
    public async Task Get_PublicApiPastLimit_Returns429WithRetryAfter(string url)
    {
        for (var i = 0; i < Limit; i++)
        {
            (await GetAsync(url)).StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests);
        }

        var response = await GetAsync(url);

        response.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        var retryAfter = response.Headers.RetryAfter?.Delta;
        retryAfter.ShouldNotBeNull();
        retryAfter.Value.ShouldBeGreaterThanOrEqualTo(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task Get_OtherClientIpAfterOneIsLimited_Returns200()
    {
        await ExhaustAsync("203.0.113.1");

        (await GetAsync("/api/providers", "203.0.113.1")).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await GetAsync("/api/providers", "198.51.100.7")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Get_InvalidClientIpHeader_SharesRemoteAddressBucket()
    {
        await ExhaustAsync(clientIp: null);

        (await GetAsync("/api/providers", "not-an-ip")).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task Get_ValidClientIpHeader_DoesNotShareRemoteAddressBucket()
    {
        await ExhaustAsync(clientIp: null);

        (await GetAsync("/api/providers", "203.0.113.1")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("/health")]
    [InlineData("/")]
    [InlineData("/providers/alpha-eor")]
    [InlineData("/robots.txt")]
    [InlineData("/sitemap.xml")]
    [InlineData("/llms.txt")]
    [InlineData("/developers")]
    [InlineData("/mcp/server-card")]
    [InlineData("/.well-known/ai-catalog.json")]
    public async Task Get_NonApiPastLimit_IsNeverLimited(string url)
    {
        await ExhaustAsync(clientIp: null);

        for (var i = 0; i <= Limit + 1; i++)
        {
            (await GetAsync(url)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }
    }

    [Fact]
    public async Task PostMcp_PastLimit_Returns429WithRetryAfter()
    {
        for (var i = 0; i < Limit; i++)
        {
            (await PostMcpAsync()).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var response = await PostMcpAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter?.Delta.ShouldNotBeNull();
    }

    [Fact]
    public async Task PostMcp_AfterApiUsedTheWindow_Returns429()
    {
        // One bucket per client IP for the JSON API and the MCP server.
        await ExhaustAsync("203.0.113.1");

        (await PostMcpAsync("203.0.113.1")).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task PostMcp_OtherClientIpAfterOneIsLimited_Returns200()
    {
        await ExhaustAsync("203.0.113.1");

        (await PostMcpAsync("198.51.100.7")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    /// <summary>Uses the whole window for <paramref name="clientIp"/> (null: no header, so the remote-address bucket).</summary>
    private async Task ExhaustAsync(string? clientIp)
    {
        for (var i = 0; i < Limit; i++)
        {
            (await GetAsync("/api/providers", clientIp)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }
    }

    /// <summary>A raw JSON-RPC <c>initialize</c> POST to /mcp, as a Streamable HTTP client sends it.</summary>
    private async Task<HttpResponseMessage> PostMcpAsync(string? clientIp = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/mcp", UriKind.Relative))
        {
            Content = new StringContent(
                """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"tests","version":"1.0"}}}""",
                Encoding.UTF8,
                "application/json"),
        };
        request.Headers.Accept.ParseAdd("application/json, text/event-stream");
        if (clientIp is not null)
        {
            request.Headers.Add(ClientIpHeader, clientIp);
        }

        return await _factory.CreateClient().SendAsync(request, TestContext.Current.CancellationToken);
    }

    private async Task<HttpResponseMessage> GetAsync(string url, string? clientIp = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(url, UriKind.Relative));
        if (clientIp is not null)
        {
            request.Headers.Add(ClientIpHeader, clientIp);
        }

        return await _factory.CreateClient().SendAsync(request, TestContext.Current.CancellationToken);
    }
}
