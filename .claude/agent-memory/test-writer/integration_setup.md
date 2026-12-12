---
name: integration-setup-gotchas
description: ApiFactory gotchas for integration tests - start the server before seeding, per-test factory isolation, import key config
metadata:
  type: feedback
---

Touch `_factory.Server` (in `InitializeAsync`) before `SeedAsync`/`QueryAsync`: migrations run on app start, so seeding first hits a DB with no tables.

/api/providers* is rate limited per client IP (`RateLimit:PermitPerMinute`, factory default 60, set via `ApiFactory.RateLimitPermitPerMinute`). TestServer requests without `CF-Connecting-IP` all share one bucket, so a shared (`IClassFixture`) factory making >60 API calls gets 429s; raise the property there. Use distinct `CF-Connecting-IP` values to get separate buckets.

**Why:** the app migrates in `Program.cs`, not in the factory; a fresh temp SQLite file is empty until the host starts.
**How to apply:** use one `ApiFactory` field per test class instance (xUnit makes a new instance per test, giving each test its own DB) rather than `IClassFixture` when tests write data. To simulate an out-of-band delete (provider removed by hand), use `QueryAsync(db => db.X.ExecuteDeleteAsync())`: it goes through the DB's FK actions (SET NULL / CASCADE) like a real delete. The import endpoint stamps `DateTimeOffset.UtcNow` directly (no TimeProvider), so a short `Task.Delay` between requests is needed to assert a timestamp moved. For endpoints gated by config (e.g. `Import:ApiKey`), set it through an init property on `ApiFactory` and always call `UseSetting` (empty string when unset) so a developer's env var cannot change a "not configured" test.

Shared `SiteSeed.Providers` is pinned by ~60 tests (admin list/edit/delete, MCP, listing counts, provider pages): adding a provider there breaks them all. When one class needs extra data, add an opt-in seed method next to it (e.g. `SiteSeed.Gamma`, a 3rd indexable EOR provider for the service-page thin guard) and call `SeedAsync` twice in that class only. Found 2026-12-09 (#18).

Public order (since 2026-12-10, replaced the completeness sort): admin-only `Provider.SortOrder` ascending, nulls last, then name, then id; no user sort anywhere. `SiteSeed.Providers` has no SortOrder, so its order equals name order and "order" asserts on it pass vacuously: set SortOrder values (in the seed step, before the first page request) so the order differs from name, price and id, and add a null provider whose name sorts first (SQLite and LINQ put nulls first, so this catches a missing nulls-last). For "not exposed publicly" checks use odd values (4826, 7351) and assert the number is absent from the page/JSON. Broad "absent word" asserts hit markup: "complete" matches `autocomplete`.

Admin API tests (2026-12-10): `Features/Admin/AdminApiClient.cs` sends `X-Import-Key` and reads JSON/ValidationProblem errors; hidden providers need `IgnoreQueryFilters()` in every `QueryAsync` that must see them (global filters on Providers and all fact tables), including migration tests at mid-history targets where `IsVisible` doesn't exist. Analyzers (warnings are errors) also run on tests: CA1861 rejects `new[] { ... }` literal arguments (use a `params string[]` helper); CA1875 wants `Regex.Count(...)` over `Regex.Matches(...).Count`; CA1859 wants `Task<int>` instead of `Task` for a private helper returning `ExecuteUpdateAsync`. `dotnet format EorProvider.slnx --include tests/` fixes test whitespace without touching `src/`.
