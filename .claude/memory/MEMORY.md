# Project memory (main session)

Short, durable facts and decisions confirmed by the user. One line each; edit rather than duplicate.

- Tests run locally before every PR, never in CI.
- PRs wait for Andrii's review and merge; Claude never merges.
- Prefer minimal solutions: no extra layers, projects or packages without a reason.
- Data migrations: a separate, EF-generated empty migration may contain only `migrationBuilder.Sql(...)` (approved for #16); generated schema migrations stay untouched.
- Services are a seeded `Services` table (`ServiceSeed`); APIs use slugs, legacy enum names are accepted as input aliases.
- EOR service slug is `employer-of-record` (renamed in #18); `eor` stays an input alias (API, `/?service=eor`, import) and `/services/eor` 301s.
- Admin API: separate endpoint per resource action (no huge update endpoint); API and admin pages share handler + contracts; `Provider.IsVisible` hides everywhere public via global query filters; public /swagger public-only, admin doc at /api/admin/openapi.json (key) and /{Admin:Path}/swagger (login).
- Directory-listing counts ("Listed on N directories", `sources`) are internal only, never public; no user sorting on public pages/API/MCP; every public provider list is ordered by admin-only `Provider.SortOrder` (nulls last), then name (2026-12-10).
- Provider data goes through the admin MCP (`/api/admin/mcp`, `Authorization: Bearer <key>`) or admin API, per the `provider-data` skill; the import script was removed and no import script runs unless Andrii explicitly asks (#45, 2026-12-12).
- #53 (2026-12-19): old `/?…sort=` links 301 (to `/services/{slug}` when the only other key is one service, else the same query without sort); retired provider slugs 301 only when a relevant target exists (`RetiredProviderSlugs`, Netherlands only), others stay 404; service titles lead with intent word + lowest price.
