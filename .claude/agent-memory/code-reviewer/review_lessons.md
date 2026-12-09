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
- Import aliases are merge keys: `MatchProviderAsync` merges into ANY provider sharing one normalized alias. Check importer alias generation (`aliases_for` in `.claude/skills/import-providers/scripts/import_providers.py`) for generic tokens ("eor", "global", "employer of record", "usa", "partners") from parentheticals / "now" / suffix stripping.
  **Why:** found 2026-12-08: `aliases_for("Papaya Global (EOR)")` emits "EOR", `"Hire Now Global"` emits "Global"; the importer had already run against prod.
  **How to apply:** any change to the importer, a new adapter, or alias matching in `UpsertSourceItemHandler`.
- Entities moved to `EorProvider.Api.Domain` (#8, 2026-12-09) but migration Designers and `AppDbContextModelSnapshot.cs` intentionally keep the old `Infrastructure.Database.Entities.*` type-name strings (EF diffs by table, `has-pending-model-changes` clean). The next real migration will rewrite those strings in the snapshot.
  **Why:** caller decided not to touch generated migrations.
  **How to apply:** don't flag the old strings; in the next migration review treat the snapshot rename churn as cosmetic and check only the Up/Down.
- `deploy.yml` deploy job is gated by `github.event_name != 'pull_request'`; new secret steps belong in that job only.
- Output cache key (VaryByQuery "*") is built from the PARSED query, so `/?` and `/?&` share the key of `/`. Any page output that branches on `Request.QueryString.HasValue` (e.g. noindex for filtered views) can poison the clean URL's cached copy. Branch on `Request.Query.Count` (same input as the key) and test `/?` then `/`. Paths are case-insensitive in the key too (`/providers/DEEL` can be served the cached `/providers/deel`).
  **Why:** found 2026-12-08 in the Razor pages review: one request to `/?` made `/` serve `noindex` for 10 minutes (verified with curl).
  **How to apply:** any cached page/endpoint whose output depends on the raw URL, headers or anything not in the cache key.
- `Provider.UpdatedAt` is set to `now` on every import PUT, even `Unchanged` items, yet the public pages/sitemap present it as "date the data changed". Flag any new consumer of `UpdatedAt` as a change date until the import only bumps it on real changes.
  **Why:** reported 2026-12-08 (Razor pages review).
  **How to apply:** sitemap lastmod, "Data updated"/"Last updated" UI, llms.txt dates.
