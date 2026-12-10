---
name: review-lessons
description: Non-obvious review checks and accepted decisions for EOR Provider (SQLite migrations/FKs, import upsert, country collapse, deploy secrets, output cache)
metadata:
  type: feedback
---

- SQLite `AlterColumn` (e.g. NOT NULL -> NULL) makes EF rebuild the table (`ef_temp_*`, `PRAGMA foreign_keys = 0`) across several separate transactions, so it is not atomic. Check with `dotnet ef migrations script <From> <To>`; suggest backing up `/var/lib/eorprovider/eorprovider.db` before such a deploy.
  **Why:** prod applies migrations on app start, and the workflow takes no DB backup.
  **How to apply:** any migration that alters existing columns or adds an FK (SQLite `AddForeignKey` also rebuilds).
- EF's SQLite rebuild does NOT run `PRAGMA foreign_key_check`: adding an FK over existing rows with unknown values (e.g. country codes vs the seeded `Countries` table, #11) migrates fine and leaves silent FK violations; later updates of those rows then fail. Ask whether prod data was checked.
  **Why:** verified with `dotnet ef migrations script AddImport AddCountries` (2026-12-09); caller confirmed prod holds only seeded upper-case codes.
  **How to apply:** any new FK on a populated table.
- Accepted in the import upsert review (2026-12-08), don't report as Critical: `BasePriceUsd` keeps its old value when no qualifying imported price exists; fact `SourceItemId` FKs are SetNull.
  **Why:** the caller listed them as known and accepted.
  **How to apply:** mention them only with new reasons.
- OpenAPI "docs-only" metadata can change runtime behaviour: `.Accepts<T>()` adds `IAcceptsMetadata` and routing answers 415 before endpoint filters (e.g. the import key filter). Body docs for `PUT /api/import/items` go through an operation transformer instead (accepted 2026-12-08).
  **Why:** caught when it broke `Put_WrongContentType_Returns400`.
  **How to apply:** in any OpenAPI/metadata diff, check for `Accepts`/`WithMetadata` on filtered endpoints and that the old status-code tests are untouched.
- Import aliases are merge keys: `MatchProviderAsync` merges into ANY provider sharing one normalized alias. Check importer alias generation (`aliases_for` in `.claude/skills/import-providers/scripts/import_providers.py`) for generic tokens ("eor", "global", "employer of record", "usa", "partners") from parentheticals / "now" / suffix stripping.
  **Why:** found 2026-12-08: `aliases_for("Papaya Global (EOR)")` emits "EOR", `"Hire Now Global"` emits "Global"; the importer had already run against prod.
  **How to apply:** any change to the importer, a new adapter, or alias matching in `UpsertSourceItemHandler`.
- `deploy.yml` deploy job is gated by `github.event_name != 'pull_request'`; new secret steps belong in that job only.
- Output cache key (VaryByQuery "*") is built from the PARSED query, so `/?` and `/?&` share the key of `/`. Any page output that branches on `Request.QueryString.HasValue` (e.g. noindex for filtered views) can poison the clean URL's cached copy. Branch on `Request.Query.Count` (same input as the key) and test `/?` then `/`. Paths are case-insensitive in the key too (`/providers/DEEL` can be served the cached `/providers/deel`).
  **Why:** found 2026-12-08 in the Razor pages review: one request to `/?` made `/` serve `noindex` for 10 minutes (verified with curl).
  **How to apply:** any cached page/endpoint whose output depends on the raw URL, headers or anything not in the cache key.
- Accepted in #9/#10/#11 review (2026-12-09): arch rule "Infrastructure outside Database doesn't depend on Domain entities" has a named exception for `Infrastructure.Web.SiteData` (guarded). Don't re-report.
- Import collapses imported per-country prices equal to any global price of the provider (step 7 of the upsert handler). Side effects to keep in mind: redundant rows are re-inserted then deleted on every import (even Unchanged), and a collapsed row is not restored if the global price later changes until its own source re-imports.
  **How to apply:** when reviewing price merge/collapse changes or BasePriceUsd logic.
- `deploy/setup.sh` runs `set -euo pipefail`, but errexit is NOT inherited into `$(...)` and a `{ a; b; }` group's status is only its last command's, so a failed early command inside a substitution/group passes silently (verified 2026-12-09 on the Cloudflare IP-range fetch, #13). Check each fallible command in deploy scripts is checked on its own.
  **How to apply:** any `X=$(...)` or `{ ...; } | ...` in deploy scripts; also that a bad Caddyfile is validated before replacing the live one.
- Client-side consent logic (`wwwroot/js/consent.js`, #19): check every state transition within ONE page view (accept -> decline -> accept, events after decline). A once-only `gaLoaded` flag both skipped the re-grant `consent update` and kept sending events (cookieless pings) after decline (found 2026-12-09).
  **How to apply:** any change to consent.js, new `data-ga-event` events, or other third-party scripts.
- `/etc/eorprovider/env` is built in deploy.yml from secrets AND vars; a value with a newline would add extra env lines. Ask for a format check in the workflow (fail with `::error::`) for each new value, as the app may silently ignore an invalid one.
- Secret/non-public areas (admin at `/{Admin:Path}`, #12): `UseSiteStatusCodePages` re-executes empty GET 4xx to `/not-found`, which renders the PUBLIC `_Layout` (GA consent.js) at the secret URL, so GA gets the path as page_location. Also no Referrer-Policy anywhere, so links from admin to public pages hand the admin URL to GA as page_referrer. Verified with curl 2026-12-09.
  **How to apply:** any page area that must not reach analytics: probe an unknown subpath and a missing-id GET with GA configured, and check Referrer-Policy on its links.
- `AdminSettings.ReservedSegments` is duplicated in `deploy.yml` (ADMIN_PATH `case` check); a new top-level route (8+ chars) must update both, nothing tests the pair (missed in the MCP review, 2026-12-09).
  **How to apply:** any new first path segment of 8-64 chars `[A-Za-z0-9_-]`. Recurred in #18 (`/services`, 2026-12-09): grep every new `@page`/`MapGet` first segment against the set.
- MCP server (ModelContextProtocol.AspNetCore 2.4.1, `/mcp`): verified 2026-12-09 by running the app and curl: POST bodies up to Kestrel's 30 MB default are read (first unauthenticated public POST); every `McpException` (plain bad input) is logged at Error with stack trace; tool calls log 3+ Information lines; non-McpException errors return a generic message (no leak). `get_eor_provider` for Deel is ~50 KB JSON (prices ~42 KB), duplicated in text + structuredContent.
  **How to apply:** any new MCP tool or public POST endpoint: check size limit, log level for client errors, and response size.
- Provider page (#17, 2026-12-09): no aliases, no Source columns/section, no Plan column; source URLs and aliases stay in DB/API/MCP only. JSON-LD has no alternateName or Offer url. Don't re-report missing source links on the page as a traceability gap.
  **How to apply:** price grouping (`PriceGroups.Build`) keys on structured fields, not `AsStated`; the importer's AsStated can carry plan or source-specific wording (employborderless "(Standard plan)", besteor "fee_as_stated"), so check which row's text a merged group shows.
- Verifying a migration on a populated legacy DB (done for #16, 2026-12-09): `dotnet ef database update <PrevMigration> --project src/EorProvider.Api --no-build --connection "Data Source=/tmp/x/x.db"`, insert rows with `python3 -I` sqlite3 (no sqlite3 CLI), update to latest, then check child row counts, `pragma foreign_key_check` and no `ef_temp_*` left. EF 10 `DropColumn` on SQLite rebuilds the table (separate transactions, `PRAGMA foreign_keys = 0` around DROP/RENAME), children (aliases, prices, countries) survive.
  **How to apply:** any migration that rebuilds `Providers` or another parent table; hand-written data SQL in its own migration is an approved exception (#16).
- When a UI control is removed but its query key still filters (#16: `entityModel`, `maxPrice` kept as hidden inputs), check that an active hidden filter is visible to the user and removable without Reset, and that an invalid hidden value does not get stuck across resubmits.
- Service pages (#18, 2026-12-09) accepted: EOR page price = `Provider.BasePriceUsd` (same as listing), other pages use lowest global Published price rows of the matching `ServiceKind`/period; `/services/eor` 301s; `eor` stays an input alias; slug rename via EF-generated `UpdateData` migration. FAQ wording for exactly 1 provider is known. Don't re-report.
  **How to apply:** for new service/country pages check which providers count toward the thin-page guard (`Slug != null` vs `SiteData.Indexable`) and that the "Compare all N" count matches the listing's filter.
- UI redesign checks (#15, 2026-12-09): a new headline number on a public page (citable by AI search) must come from the shared `SiteStats`/`SiteData` so llms.txt and the page agree, and its label must match what it counts (e.g. "countries covered" vs countries with per-country rows). Sticky header => check `scroll-padding-top` for `#main`/`/about#privacy` anchors and focus-not-obscured (WCAG 2.4.11), and its height at 320px. Tables restyled with `display:block/grid` (data-label cards) can lose table semantics in Safari; suggest explicit ARIA roles.
  **How to apply:** any layout/CSS change to header, table display or hero stats.
- Contact form (#20, 2026-12-10) accepted per plan: messages stored in DB only (no SMTP/Turnstile), admin page only (no admin API), honeypot `website` redirects 303 without saving, 5 POSTs/IP/10 min incl. invalid ones (bare 429), output cache removed via `[NeverOutputCache]` marker + `WebSetup.NeverCacheMarkedPages` Finally convention. Don't re-report.
  **How to apply:** any new public form: needs `[NeverOutputCache]`, rate-limit policy, and a body size limit (Kestrel default 30 MB; only `/mcp` is capped). User-entered emails rendered as `mailto:` can carry `?cc=/&body=` ([EmailAddress] only checks one '@').
