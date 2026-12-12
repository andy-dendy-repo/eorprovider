---
name: mcp-testing
description: Testing /mcp and the admin /api/admin/mcp with the ModelContextProtocol C# client over ApiFactory - wiring, tool error prefix, structured content shapes, unknown-tool behaviour, rate-limit cost per connect
metadata:
  type: feedback
---

Found on 2026-12-09 writing the MCP server tests (helper `tests/EorProvider.IntegrationTests/Mcp.cs`).

- The SDK client works fine against TestServer: `new HttpClientTransport(new HttpClientTransportOptions { Endpoint = new Uri(http.BaseAddress!, "/mcp"), TransportMode = HttpTransportMode.StreamableHttp }, factory.CreateClient(), null, ownsHttpClient: true)` then `McpClient.CreateAsync`. No extra package: ModelContextProtocol.Core comes through the Api project reference.
- At protocol 2026-07-28 (SDK default) the client sends `server/discover`, not `initialize`; pass `McpClientOptions.ProtocolVersion` to test older versions. `client.NegotiatedProtocolVersion` proves a version is accepted.
- A tool that throws `McpException("msg")` comes back as `IsError = true` with text `An error occurred invoking '<tool>': msg`, so assert with `ShouldContain`, never `ShouldStartWith`.
- `CallToolResult.StructuredContent`: turn it into a `JsonElement` with `JsonSerializer.SerializeToElement` and read camelCase properties.
- Rate limiting happens before the MCP handler, so raw `initialize` POSTs (Accept `application/json, text/event-stream`) count exactly one request each; good for 429 tests.
- A 405 with a body puts `Allow` in `response.Content.Headers.Allow`, not `response.Headers`.

- Admin server (#45, 2026-12-12): `Mcp.ConnectAdminAsync(factory)` sends `Authorization: Bearer`; the factory needs `ImportApiKey = AdminClient.Key`. Tools returning a list come back as structured `{"result": [...]}` (use `Mcp.Items`); tools returning `string` have no structured content (use `Mcp.Text`).
- Calling a tool the server doesn't have (admin tool on /mcp, public tool on the admin server) is a protocol error: `CallToolAsync` throws `McpException`; it is NOT an `IsError` result. Use `Should.ThrowAsync<McpException>`.
- Tool argument objects: plain `Dictionary<string, object?>` (nested for record parameters, dates as "yyyy-MM-dd" strings) serialize fine.
- Admin validation errors for list inputs are keyed by index (`services[0]: ...`), not by the list name.

**Why:** each of these cost a failed run or a guess on first contact.
**How to apply:** any new MCP tool or change to `/mcp`. Related: [[integration-setup-gotchas]]
