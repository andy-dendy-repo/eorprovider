---
name: gotchas-dotnet-env
description: Environment and EF/SQLite gotchas hit while implementing in this repo (dotnet run port, required members vs existing tests, enum columns added to existing tables)
metadata:
  type: project
---

- `dotnet run --project src/EorProvider.Api` uses launchSettings: it listens on http://localhost:5080 regardless of ASPNETCORE_URLS. Override the DB with `ConnectionStrings__Default=...`; no `sqlite3` CLI in the sandbox (use python3's sqlite3 module).
- Making a Provider property `required` breaks compilation of existing tests (they use object initializers) and the solution build fails; implementers may not edit tests. Prefer nullable/optional new members, or flag it in the plan.
  **Why:** the 2026-12-08 import work had to make `Provider.Slug` nullable for this reason (unique index still fine: SQLite allows many NULLs).
- A non-null enum-as-string column added to an existing table gets `defaultValue: ""` in the generated migration, which fails to parse when reading old rows. Add `.HasDefaultValue(TheEnum.Unknown)` before generating.
- Minimal API binds the body before endpoint filters run; to make an auth filter run before JSON parsing, take `HttpRequest` and `ReadFromJsonAsync` in the handler.
- OpenAPI (.NET 10, Microsoft.OpenApi 2.x): types live in namespace `Microsoft.OpenApi` (no `.Models`). An endpoint-level `AddOpenApiOperationTransformer` with `new OpenApiSecuritySchemeReference(id, context.Document)` serializes fine even though the scheme is added by a document transformer (which runs later). Smoke-check with `curl localhost:5080/openapi/v1.json`.
- EF Core SQLite cannot ORDER BY (or compare) `DateTimeOffset` columns (e.g. `Provider.UpdatedAt`): NotSupportedException at runtime, build is fine, in-memory unit tests pass. `.UtcTicks`/`.UtcDateTime` don't translate; `.ToString()` does (CAST to TEXT). Flag it when a plan sorts/filters by a DateTimeOffset.
- `string.ToLower()` in EF predicates trips CA1304/CA1311/CA1862 (warnings = errors); culture overloads aren't translatable, so suppress with a scoped `#pragma` and a comment.
- `[AsParameters]` record with `[FromQuery(Name = "camelName")]` on primary-ctor params binds and shows camelCase names in OpenAPI.
- Bash tool shells don't source `~/.bashrc`: prefix commands with `export DOTNET_ROOT=$HOME/.dotnet PATH=$HOME/.dotnet:$HOME/.dotnet/tools:$PATH` or `dotnet` is "command not found".
- `dotnet ef migrations remove` regenerates `AppDbContextModelSnapshot.cs` from the previous Designer with cosmetic diffs (`ToTable("X", (string)null)`); after an add/remove check, `git checkout --` the snapshot so Migrations stays untouched.
- Adding an FK to an existing SQLite column makes EF rebuild the table (`ef_temp_X` + copy). The copy runs with `foreign_keys` ON, so any existing orphan value (unknown code, or wrong case: FK compare is BINARY) fails the whole migration with `SQLite Error 19: FOREIGN KEY constraint failed`; it rolls back cleanly, but `MigrateDatabaseAsync` on start then crash-loops. Test with `dotnet ef database update <Prev> --connection "Data Source=/tmp/x.db"`, insert rows via python3 sqlite3, then update.
- `dotnet ef migrations script A B --no-build` right after `migrations add` says "migration not found"; build first (drop `--no-build`).
- No XML doc file is generated, so `<param>` docs do not reach OpenAPI. For a field description use `[property: System.ComponentModel.Description("...")]` on the positional record parameter; it shows even in schemas inlined via `GetOrCreateSchemaAsync`.
- No `caddy`/`shellcheck` in the sandbox. To validate a Caddyfile rendered by `deploy/setup.sh`, download the release tarball from GitHub into /tmp and run `caddy adapt --config <file> --adapter caddyfile` (the "not formatted" warning is just 2-space indent, pre-existing).

- Repeated query keys (`service=a&service=b`) reach a minimal-API `string?` param (and `Request.Query[key].ToString()`) joined with commas: comma-list parsers handle them with no `string[]` change, so the OpenAPI shape stays the same.
- Replacing a column with a table without losing data: (a) keep the old column mapped via a temp property `.HasColumnName("Old")` → generate; (b) empty migration + `migrationBuilder.Sql` copy (and a reverse Down); (c) drop the property → generate. EF SQLite `DropColumn` kept child FK rows (no cascade). Verify Up and Down with `dotnet ef database update <Name> --connection "Data Source=/tmp/x.db"` on rows inserted at main's schema.
- The import content hash covers the *normalized* payload: changing normalization (e.g. service names → slugs) makes every item `changed` on the next import (new versions, `UpdatedAt` bump). Flag it.
- `pgrep -f EorProvider.Api` matches the Bash tool's own command line; check the port with `ss -ltnp | grep 5080` instead.
- Page smoke runs: the dev DB has no providers. Copy it to /tmp, insert a `Providers` row + child rows with python3 sqlite3 (enum columns are strings of the enum names, e.g. `ContractorManagement`, not `Contractor`; a bad name 500s the page), then `dotnet run` with `ConnectionStrings__Default`. A previous `timeout N dotnet run` still holding 5080 makes the new one fail to bind silently in the background; wait for it to exit.

**How to apply:** check these before schema changes, smoke runs and auth filters. Related: [[implementer-memory]]
