using System.Net.Http.Headers;
using System.Text.Json;
using EorProvider.Api.Infrastructure.Web;
using EorProvider.IntegrationTests.Features.Admin;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace EorProvider.IntegrationTests;

/// <summary>
/// Connects the SDK's own <see cref="McpClient"/> to the in-memory app at <c>/mcp</c> or the admin server at
/// <c>/api/admin/mcp</c> (Streamable HTTP over the factory's HttpClient), and reads tool results. Each public connect costs 2
/// rate-limited POSTs (initialize + initialized notification); the admin server is not rate limited.
/// </summary>
public static class Mcp
{
    public static async Task<McpClient> ConnectAsync(ApiFactory factory, string? clientIp = null, string? protocolVersion = null)
    {
        ArgumentNullException.ThrowIfNull(factory);
        var http = factory.CreateClient();
        if (clientIp is not null)
        {
            http.DefaultRequestHeaders.Add("CF-Connecting-IP", clientIp);
        }

        return await ConnectAsync(http, McpSetup.Path, protocolVersion);
    }

    /// <summary>
    /// Connects to the admin server at <c>/api/admin/mcp</c> with <c>Authorization: Bearer &lt;key&gt;</c> (what a Claude
    /// connector sends). The factory must set <c>ImportApiKey = AdminClient.Key</c>.
    /// </summary>
    public static Task<McpClient> ConnectAdminAsync(ApiFactory factory, string key = AdminClient.Key) =>
        ConnectAdminAsync(factory, http => http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key));

    /// <summary>Connects to the admin server with the access key sent by <paramref name="authorize"/> (headers on the client).</summary>
    public static async Task<McpClient> ConnectAdminAsync(ApiFactory factory, Action<HttpClient> authorize)
    {
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(authorize);
        var http = factory.CreateClient();
        authorize(http);
        return await ConnectAsync(http, McpSetup.AdminPath, protocolVersion: null);
    }

    private static async Task<McpClient> ConnectAsync(HttpClient http, string path, string? protocolVersion)
    {
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions { Endpoint = new Uri(http.BaseAddress!, path), TransportMode = HttpTransportMode.StreamableHttp },
            http,
            loggerFactory: null,
            ownsHttpClient: true);
        return await McpClient.CreateAsync(
            transport,
            protocolVersion is null ? null : new McpClientOptions { ProtocolVersion = protocolVersion },
            loggerFactory: null,
            TestContext.Current.CancellationToken);
    }

    public static async Task<CallToolResult> CallAsync(McpClient client, string tool, IReadOnlyDictionary<string, object?>? arguments = null)
    {
        ArgumentNullException.ThrowIfNull(client);
        return await client.CallToolAsync(tool, arguments, cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>The structured result of a successful call (fails on a tool error).</summary>
    public static JsonElement Structured(CallToolResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        (result.IsError ?? false).ShouldBeFalse(ErrorText(result));
        result.StructuredContent.ShouldNotBeNull();
        return JsonSerializer.SerializeToElement(result.StructuredContent);
    }

    /// <summary>The array result of a successful call to a tool returning a list (the SDK wraps it as <c>{"result": [...]}</c>).</summary>
    public static JsonElement Items(CallToolResult result)
    {
        var structured = Structured(result);
        return structured.ValueKind == JsonValueKind.Array ? structured : structured.GetProperty("result");
    }

    /// <summary>The text of a successful call (fails on a tool error).</summary>
    public static string Text(CallToolResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        (result.IsError ?? false).ShouldBeFalse(ErrorText(result));
        return ErrorText(result);
    }

    /// <summary>The text of a tool error (fails when the call succeeded).</summary>
    public static string Error(CallToolResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        (result.IsError ?? false).ShouldBeTrue("expected a tool error");
        return ErrorText(result);
    }

    private static string ErrorText(CallToolResult result) =>
        string.Join('\n', result.Content.OfType<TextContentBlock>().Select(block => block.Text));
}
