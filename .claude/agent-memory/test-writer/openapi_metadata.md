---
name: openapi-metadata-changes-routing
description: OpenAPI metadata like .Accepts<T>() changes runtime routing (415 before filters); API changes need the OpenAPI snapshot regenerated
metadata:
  type: feedback
---

`.Accepts<T>("application/json")` is not docs-only: it adds `IAcceptsMetadata`, and routing answers a wrong Content-Type with 415 before endpoint filters or the handler run. Found on 2026-12-08 when the Swagger change broke `UpsertSourceItemTests.Put_WrongContentType_Returns400`, which expects 400.

**Why:** plans can say "no behaviour change" for OpenAPI annotations even when that is false.
**How to apply:** for any OpenAPI or metadata change, always run the whole existing suite, not just the new docs tests. Treat a 415 vs 400 or 401 change as a production regression to report, and never edit the old test to match. Related: [[integration-setup-gotchas]]

Since 2026-12-09 `OpenApiSnapshotTests` pins `/openapi/v1.json` to the checked-in `openapi.v1.json`: any API shape change fails it. After reviewing the diff, regenerate with `UPDATE_SNAPSHOTS=1 dotnet test --project tests/EorProvider.IntegrationTests --filter-class "*OpenApiSnapshotTests"` (xUnit v3 on MTP takes `--filter-class` directly, no `--`).

Since 2026-12-10 the same class also pins the admin document (`/api/admin/openapi.json`, needs the key) to `openapi.admin.json`; the same UPDATE_SNAPSHOTS command rewrites both.
