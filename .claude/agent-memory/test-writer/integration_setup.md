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
