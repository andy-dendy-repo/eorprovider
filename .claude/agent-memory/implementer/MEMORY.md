# implementer memory

Non-obvious lessons for this agent. One line each; edit rather than duplicate.
- [Repo gotchas](gotchas_dotnet_env.md) — run port 5080, required members break tests, enum column defaults, filter vs body binding, SQLite DateTimeOffset ORDER BY, ToLower CA rules, FK-on-existing-column migrations, column→table data migrations, repeated query keys, import hash on normalization, OpenAPI descriptions, HasData UpdateData, Infrastructure entity rule, ServiceProvider clash, EOR price = BasePriceUsd everywhere, brute-force copy length bounds, query filters, bool default sentinel, CA1000, MapOpenApi docs, pre-binding auth
- [Razor Pages gotchas](gotchas_razor_pages.md) — route regex brackets, ld+json encoding, @model/@page name clashes, output cache in tests, status-code re-exec keeps method, admin route mounting, rate-limit smoke, empty-body re-exec, guard tests with page lists, headless chrome screenshots, exact-markup tests, Context in pages, ModelState key case, implicit Required
- [MCP SDK gotchas](gotchas_mcp.md) — internal protocol list, McpException text, structured list wrap, GET /mcp coexistence, smoke curl, STJ + escaping
