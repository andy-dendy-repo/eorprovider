using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace EorProvider.IntegrationTests;

/// <summary>
/// Connects the SDK's own <see cref="McpClient"/> to the in-memory app at <c>/mcp</c> (Streamable HTTP over the factory's
/// HttpClient), and reads tool results. Each connect costs 2 rate-limited POSTs (initialize + initialized notification).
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

        var transport = new HttpClientTransport(
            new HttpClientTransportOptions { Endpoint = new Uri(http.BaseAddress!, "/mcp"), TransportMode = HttpTransportMode.StreamableHttp },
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
