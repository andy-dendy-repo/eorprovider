# EOR Provider

One-page, fast, neutral comparison directory of Employer of Record (EOR) providers, built to be cited by AI search (ChatGPT, Perplexity, Claude).

| Concern | Choice |
|---|---|
| Runtime | .NET 10, ASP.NET Core minimal APIs, one solution `EorProvider.slnx` |
| Architecture | Vertical slices: `src/EorProvider.Api/Features/<Area>/<Slice>/` |
| Data | SQLite + EF Core (migrations applied on app start; no mapping libraries) |
| Hosting | One DigitalOcean Ubuntu droplet (systemd + Caddy), DNS on Cloudflare |
| CI/CD | GitHub Actions: build → deploy on push to `main`. **Tests never run in CI.** |

## Layout

- `src/EorProvider.Api/`
  - `Features/<Area>/<Slice>/`: everything one use case needs (endpoint, query, request/response types). A slice never references another slice.
  - `Domain/`: entities and enums, plain POCOs (no EF attributes), plus pure business rules/specifications shared by slices (e.g. `Provider.Indexable`, `ProviderOrder.InEditorsOrder`, `PriceRules`, `ServicePages`). Depends on nothing in `Infrastructure`, `Features`, EF Core or ASP.NET Core (ArchTests).
  - `Infrastructure/`: plumbing only (`AppDbContext`, migrations, EF loading queries, web helpers, seeds and import resolvers); shared query predicates and price/indexing rules go in `Domain`. May use `Domain`; never references `Features`.
  - `wwwroot/`: the static page.
- `tests/EorProvider.UnitTests`: pure logic, no I/O.
- `tests/EorProvider.IntegrationTests`: HTTP against the real app (`ApiFactory`) on a temp SQLite file.
- `tests/EorProvider.ArchTests`: ArchUnitNET rules for slices. Rules and arch tests change together.
- `deploy/`: idempotent droplet setup (`setup.sh`, run by the workflow) and docs. `.github/workflows/deploy.yml`: CI/CD.

## Commands

```bash
dotnet build EorProvider.slnx                       # warnings are errors
dotnet test --solution EorProvider.slnx             # ALL tests (xUnit v3, Microsoft Testing Platform)
dotnet test --project tests/EorProvider.ArchTests   # one project while iterating
dotnet format EorProvider.slnx --verify-no-changes
dotnet run --project src/EorProvider.Api            # http://localhost:5080
UPDATE_SNAPSHOTS=1 dotnet test --project tests/EorProvider.IntegrationTests --filter-class "*OpenApiSnapshotTests"  # rewrite openapi.v1.json after an intended API change
dotnet tool restore                                 # dotnet-ef
```

## Conventions

- One endpoint per slice file `XxxEndpoint.cs`: a static class with `MapXxx(this IEndpointRouteBuilder)`, registered in `Program.cs`.
- Queries live in the slice: `AsNoTracking()` + `Select` projection into the response record. Anything user-driven (sort, filters) maps through a whitelist; no raw SQL with user input.
- Razor pages live in their slice next to the endpoint and share its query/handler: `XxxPage.cshtml` + `XxxPageModel` in `XxxPage.cshtml.cs`. A page with no API is its own slice (`Features/Site/About`); admin pages go in `Features/Admin/<Slice>/`. Shared layout only in `Features/Shared/` and `Features/_ViewImports.cshtml`/`_ViewStart.cshtml`, which must not reference slices.
- Admin API: slices in `Features/Admin/<Slice>/` map routes on the `/api/admin/providers` group (`AdminApi.MapAdminProviders`, key via `ImportKeyFilter`: `X-Import-Key` or `Authorization: Bearer`, admin OpenAPI doc only). One endpoint per resource action, never a bulk update. The slice's static handler returns `AdminResult<T>` and is shared with its admin page; the input record is both the JSON body and the page `Input`. Admin queries and the import use `IgnoreQueryFilters()` (hidden providers are filtered out everywhere else).
- MCP tools (`XxxTool.cs`, `[McpServerToolType]`) live in the slice whose handler they call, like Razor pages; server setup is `Infrastructure/Web/McpSetup.cs`. Public tools: endpoint `/mcp`. Admin tools (`admin_*`) live in `Features/Admin/<Slice>/`, call the same `AdminResult<T>` handler as the endpoint (`ToToolResult` → tool error) and are served only on `/api/admin/mcp` (access key); `McpToolSets` splits them by namespace, so never register tools with `WithToolsFromAssembly`. Admin MCP is never listed on public surfaces (server card, ai-catalog, `/developers`, llms.txt).
- Entities live in `Domain/`, configured in `AppDbContext.OnModelCreating`.
- Schema changes: edit the entity, then `dotnet ef migrations add <Name> --project src/EorProvider.Api --output-dir Infrastructure/Database/Migrations`. Never hand-edit generated migrations. The app creates/migrates the DB on start (`MigrateDatabaseAsync`).
- Packages: central versions in `Directory.Packages.props`. Never pick versions from memory; use `dotnet add package`.
- API shape changes update the OpenAPI snapshot (`tests/EorProvider.IntegrationTests/Infrastructure/OpenApi/openapi.v1.json`) in the same PR.
- Countries come from the seeded `Countries` table (`Infrastructure/Database/CountrySeed.cs`); country columns are FKs to it. The import maps codes and English names to it (`CountryResolver`).
- Keep it minimal: no new projects, layers or libraries without a reason in the plan.
- Provider data is added and updated one provider at a time through the admin MCP/API (`.claude/skills/provider-data`); never run an import script unless Andrii explicitly asks.

## Workflow (plan-first, every task)

Use `/develop-feature`. In short:

1. **Plan** (this session, plan mode): restate the task, research if needed (`microsoft-docs`, `context7`, web), write the plan, get the user's OK.
2. **Implement**: delegate to the `implementer` subagent with the approved plan.
3. **Test**: delegate to the `test-writer` subagent; it writes tests and runs ALL of them locally until green.
4. **Review**: delegate to the `code-reviewer` subagent; fix Critical findings (back to 2–3).
5. **PR**: branch, conventional commit, open a PR with the plan and the real test summary. **Never merge.** The user approves and merges.

## Memory

- Project facts and decisions for the main session: `.claude/memory/MEMORY.md` (imported below). Append a line when the user confirms a convention or decision; keep it short and current.
- Subagents keep their own memory in `.claude/agent-memory/<agent>/` (`memory: project`).

@.claude/memory/MEMORY.md
