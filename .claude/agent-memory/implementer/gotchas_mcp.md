---
name: gotchas-mcp
description: ModelContextProtocol C# SDK (2.4.x) gotchas hit while building the /mcp server (internal protocol list, error text, structured content shape, GET /mcp coexistence, smoke curl headers)
metadata:
  type: project
---

- SDK docs are in the package: `~/.nuget/packages/modelcontextprotocol.{core,aspnetcore}/<ver>/lib/net10.0/*.xml` (and `modelcontextprotocol/` for `AddMcpServer`/`WithToolsFromAssembly`). `McpProtocolVersions` is *internal*; get the supported revisions with `strings -el ModelContextProtocol.Core.dll | grep -E '^20[0-9]{2}-[0-9]{2}-[0-9]{2}$'` (2.4.1: 2024-11-05 … 2026-07-28). `McpSetup.ProtocolVersions` is hard-coded from that; update on package bump.
- `throw new McpException(msg)` from a tool → `isError: true`, text `An error occurred invoking '<tool>': <msg>`. Any other exception → generic text only.
- `UseStructuredContent = true` with a list return type wraps it: `structuredContent: {"result": [...]}`; records come out camelCase.
- With `WithHttpTransport(o => o.Stateless = true)`, a separate `MapGet("/mcp")` does not clash with `MapMcp("/mcp")` (GET hits ours; DELETE gets the SDK's 405).
- Smoke: POST with `Content-Type: application/json`, `Accept: application/json, text/event-stream`; answers are SSE (`data: ` lines). After initialize, send `MCP-Protocol-Version: 2025-11-25`. Seed a copy of the dev DB in /tmp (`ConnectionStrings__Default`) rather than writing to `src/EorProvider.Api/eorprovider.db`.
- System.Text.Json default encoder writes `+` as `+` (e.g. in media types); use `JavaScriptEncoder.UnsafeRelaxedJsonEscaping` only for bodies served as JSON, never inside HTML.
- Unknown tool arguments (e.g. a removed `sort`) are ignored by the SDK binding: the call succeeds, no `isError`. Removing a tool parameter does not break old callers.

- Per-endpoint tool sets (2.4.1, verified in StreamableHttpHandler.CreateSessionAsync): stateless → `IOptionsFactory<McpServerOptions>.Create` builds FRESH options per request, then `ConfigureSessionOptions(ctx, options, ct)`; assigning `options.ToolCollection`/`ServerInfo`/`ServerInstructions` there is per request. `McpServerOptionsSetup` *adds* DI-registered tools into any pre-set collection, so with shared prebuilt collections (`McpToolSets`) never use `WithTools*`. Stateless servers don't subscribe to collection `Changed`. SDK source: raw.githubusercontent.com/modelcontextprotocol/csharp-sdk/v2.4.1/... (gh api to that repo is blocked).
- Complex record tool params (e.g. `ProviderInput provider`) bind camelCase from JSON args and their `[Description]`s land in the schema.

**How to apply:** check before touching MCP setup or tools. Related: [[gotchas-razor-pages]], [[gotchas-dotnet-env]]
