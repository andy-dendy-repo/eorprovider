# Project memory (main session)

Short, durable facts and decisions confirmed by the user. One line each; edit rather than duplicate.

- Tests run locally before every PR, never in CI.
- PRs wait for Andrii's review and merge; Claude never merges.
- Prefer minimal solutions: no extra layers, projects or packages without a reason.
- Data migrations: a separate, EF-generated empty migration may contain only `migrationBuilder.Sql(...)` (approved for #16); generated schema migrations stay untouched.
- Services are a seeded `Services` table (`ServiceSeed`); APIs use slugs, legacy enum names are accepted as input aliases.
- EOR service slug is `employer-of-record` (renamed in #18); `eor` stays an input alias (API, `/?service=eor`, import) and `/services/eor` 301s.
- Admin API: separate endpoint per resource action (no huge update endpoint); API and admin pages share handler + contracts; `Provider.IsVisible` hides everywhere public via global query filters; public /swagger public-only, admin doc at /api/admin/openapi.json (key) and /{Admin:Path}/swagger (login).
- Directory-listing counts ("Listed on N directories", `sources`) are internal only, never public; default listing sort is `-completeness` (6 provider fields + published terms + ratings) until the #22 score lands (2026-12-10).
