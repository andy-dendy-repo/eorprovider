---
name: openapi-metadata-changes-routing
description: OpenAPI "docs-only" endpoint metadata like .Accepts<T>() changes runtime routing (415 before filters); existing behaviour tests catch it
metadata:
  type: feedback
---

`.Accepts<T>("application/json")` is not docs-only: it adds `IAcceptsMetadata`, and routing answers a wrong Content-Type with 415 before endpoint filters or the handler run. Found on 2026-12-08 when the Swagger change broke `UpsertSourceItemTests.Put_WrongContentType_Returns400`, which expects 400.

**Why:** plans can say "no behaviour change" for OpenAPI annotations even when that is false.
**How to apply:** for any OpenAPI or metadata change, always run the whole existing suite, not just the new docs tests. Treat a 415 vs 400 or 401 change as a production regression to report, and never edit the old test to match. Related: [[integration-setup-gotchas]]
