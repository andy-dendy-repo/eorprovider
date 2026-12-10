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

Default sort is `-completeness` (2026-12-10). In `SiteSeed.Providers` and the original ListProvidersTests seed, completeness order equals name order, so a "default order" assert on them passes vacuously; add a provider (or terms/ratings) that makes the two orders differ, ideally so each formula component (NotPublished excluded, ratings counted) flips the result if wrong. Listing filter tests without `sort=` now follow completeness order, not names.

Admin API tests (2026-12-10): `Features/Admin/AdminApiClient.cs` sends `X-Import-Key` and reads JSON/ValidationProblem errors; hidden providers need `IgnoreQueryFilters()` in every `QueryAsync` that must see them (global filters on Providers and all fact tables), including migration tests at mid-history targets where `IsVisible` doesn't exist. Analyzer CA1861 (warnings are errors) rejects `new[] { ... }` literal arguments in tests: use a `params string[]` helper. `dotnet format EorProvider.slnx --include tests/` fixes test whitespace without touching `src/`.
