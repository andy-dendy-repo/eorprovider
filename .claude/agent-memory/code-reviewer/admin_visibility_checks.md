---
name: admin-visibility-checks
description: Review checks for the admin API key guard, admin Swagger guard and Provider.IsVisible global query filters (#admin-api, 2026-12-10)
metadata:
  type: feedback
---

- The `X-Import-Key` guard is a middleware (`UseImportKey`) that only acts on endpoints with `RequireImportKey()` metadata. A route mapped under `/api/admin` outside `AdminApi.MapAdminProviders` is UNGUARDED. `ImportKeyFilterTests.GuardedRoutes` is a hand-kept list.
  **Why:** a forgotten route fails open; nothing enumerates the EndpointDataSource.
  **How to apply:** any new admin/import endpoint: check it is on the group (or calls RequireImportKey) and is in GuardedRoutes.
- Visibility = EF global query filters on Provider and every fact/alias/ProviderService (`Providers.Any(p => p.Id == x.ProviderId && p.IsVisible)`). `SourceItems`/`Sources` have NO filter: a public query that starts from them can leak hidden providers. Admin/import queries need `IgnoreQueryFilters()`, including `ExecuteDelete/ExecuteUpdate` (silently a no-op on hidden rows otherwise).
  **How to apply:** grep new `db.SourceItems`/`db.Sources` in public slices and every query in admin/import code.
- Recipe that verified #admin-api (2026-12-10): run the built app with `ConnectionStrings__Default`, `Admin__Path`, `Import__ApiKey`, `ASPNETCORE_URLS` and `dotnet run --no-build --no-launch-profile`; create/hide a provider via the API and grep `/`, `/api/providers`, `/providers/{slug}`, sitemap, llms.txt, service pages, `?country=`, MCP `tools/call`; log in with curl (scrape `__RequestVerificationToken`) to test page POSTs, returnUrl and admin Swagger (`//`, case, `./` variants).
- Accepted design (plan approved by Andrii): the import key also opens the full admin API (incl. DELETE); admin API is not rate limited. Do not re-report as Critical.

- Admin MCP (#45, 2026-12-12): one SDK registration, tool set picked per request in `ConfigureSessionOptions` by endpoint metadata (stateless only). Split is by namespace (`Features.Admin` = admin): fail-closed for public tools moved under Admin, but an admin tool placed OUTSIDE `Features.Admin` is served publicly. Arch rule ties `admin_` names to the namespace. Verified live: `/API/Admin/MCP` and trailing slash hit the guard, `/sse`/`/message` not mapped, public `/mcp` with Bearer still public tools, 200 carries `no-cache,no-store`.
  **How to apply:** any new `[McpServerToolType]` or change to `McpToolSets`/`ConfigureSessionOptions`/`Stateless`: check namespace, name prefix, and that no `WithToolsFromAssembly`/`WithTools` DI registration came back (it adds tools to both servers).

Related: [[review-lessons]]
