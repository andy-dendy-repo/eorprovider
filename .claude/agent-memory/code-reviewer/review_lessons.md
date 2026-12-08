---
name: review-lessons
description: Non-obvious review checks and accepted decisions for EOR Provider (SQLite migrations, import upsert, deploy secrets)
metadata:
  type: feedback
---

- SQLite `AlterColumn` (e.g. NOT NULL -> NULL) makes EF rebuild the table (`ef_temp_*`, `PRAGMA foreign_keys = 0`) across several separate transactions, so it is not atomic. Check with `dotnet ef migrations script <From> <To>`; suggest backing up `/var/lib/eorprovider/eorprovider.db` before such a deploy.
  **Why:** prod applies migrations on app start, and the workflow takes no DB backup.
  **How to apply:** any migration that alters existing columns.
- Accepted in the import upsert review (2026-12-08), don't report as Critical: `BasePriceUsd` keeps its old value when no qualifying imported price exists; fact `SourceItemId` FKs are SetNull.
  **Why:** the caller listed them as known and accepted.
  **How to apply:** mention them only with new reasons.
- OpenAPI "docs-only" metadata can change runtime behaviour: `.Accepts<T>()` adds `IAcceptsMetadata` and routing answers 415 before endpoint filters (e.g. the import key filter). Body docs for `PUT /api/import/items` go through an operation transformer instead (accepted 2026-12-08).
  **Why:** caught when it broke `Put_WrongContentType_Returns400`.
  **How to apply:** in any OpenAPI/metadata diff, check for `Accepts`/`WithMetadata` on filtered endpoints and that the old status-code tests are untouched.
- `deploy.yml` deploy job is gated by `github.event_name != 'pull_request'`; new secret steps belong in that job only.
