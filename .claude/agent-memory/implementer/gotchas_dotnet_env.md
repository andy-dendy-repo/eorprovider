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
- `pgrep -f EorProvider.Api` matches the Bash tool's own command line, and `ss` is not installed: check the port with `curl -s localhost:5080/health` (loop until it fails before starting a new run).
- Page smoke runs: the dev DB has no providers. Copy it to /tmp, insert a `Providers` row + child rows with python3 sqlite3 (enum columns are strings of the enum names, e.g. `ContractorManagement`, not `Contractor`; a bad name 500s the page), then `dotnet run` with `ConnectionStrings__Default`. A previous `timeout N dotnet run` still holding 5080 makes the new one fail to bind silently in the background; wait for it to exit.

- Changing a value in a `HasData` seed (e.g. `ServiceSeed` slug) makes `migrations add` generate an `UpdateData` migration: no hand-written `Sql` needed.
- `ServiceSeed.LegacyAliases` (and similar maps) are `OrdinalIgnoreCase`: adding `["eor"]` next to `["Eor"]` throws a duplicate-key error at type init.
- ArchTests forbid Domain entity classes in `Infrastructure` outside `Infrastructure.Database`: shared EF loading queries go in `Infrastructure/Database`; pure rules/specs (`Provider.Indexable`, `PriceRules`, `ServicePages`) live in `Domain` (2026-12-10 refactor).
- `Domain` cannot use `ServiceSeed.Id`, so `ServicePages.Offering` filters via `ps.Service!.Slug`: in-memory `.Compile()` tests must set `ProviderService.Service`, not only `ServiceId` (NRE otherwise). SQL on SQLite is fine.
- In `ProviderPage.cshtml.cs` the page model has a `Provider` property: static entity members need `Domain.Provider.X`.
- Don't name a slice type `ServiceProvider`: clashes with `Microsoft.Extensions.DependencyInjection.ServiceProvider` from the Web SDK implicit usings.
- Consistency (geo-seo rule 8): anywhere an EOR price per employee-month is shown (service page, summaries, llms.txt), use `Provider.BasePriceUsd`, never recompute from `ProviderPrices`; rows only supply as-stated text/date. Seed providers may have a BasePriceUsd and no price rows.
- Length-bounded copy (meta description 120-160): brute-force all slugs x stats shapes (counts 1..999, prices $1..$99,999, singular/plural) in a throwaway python port before claiming the bound holds; gaps appear where one candidate is just under 120 and the next over 160.
- Thin-page guards count only providers whose own page is indexable (`Provider.IsIndexable`), while lists still show all slugged providers (user-approved review fix, #18). `Infrastructure.Database` may reference `Infrastructure.Web` helpers (e.g. `Display`).

- EF global query filters (`Provider.IsVisible`, child facts via `Providers.Any(...)` subquery) are applied to every query, including tests that query at an *intermediate* migration (`ProviderServicesMigrationTests`): the SQL references a column that doesn't exist yet → SqliteException. Such test queries need `IgnoreQueryFilters()`. Admin/import code must call `IgnoreQueryFilters()` (and avoid `FindAsync`, which applies filters).
- Non-null bool with DB default true: `.HasDefaultValue(true).HasSentinel(true)` + CLR `= true`; without the sentinel an explicit `false` is skipped on insert and the DB default wins.
- CA1000 (warnings = errors): no static factory methods on a generic type; put them in a non-generic static class of the same name (`AdminResult.Ok<T>()`).
- `MapOpenApi(pattern)` must contain `{documentName}`; pin a fixed URL with a regex constraint (`/api/{documentName:regex(^admin$)}/openapi.json`). The default `/openapi/{documentName}.json` serves *every* registered document, so constrain it too. Default `ShouldInclude` puts ungrouped endpoints in every document: set it explicitly per document.
- Auth on many endpoints before body binding: endpoint metadata (`builder.Add(e => e.Metadata.Add(...))`) + a middleware after `UseRouting` that checks `GetEndpoint()?.Metadata` (see `ImportKeyFilter`). `ProducesResponseTypeMetadata` has a public ctor for the 401/404 docs.
- New timestamp columns that must be sorted (admin lists "newest first"): use `DateTime` UTC (`clock.GetUtcNow().UtcDateTime`), which SQLite orders as TEXT, not `DateTimeOffset` (#20 ContactMessage.CreatedAt).
- To print copy output (titles/descriptions) without writing tests: a throwaway file-based app in /tmp with `#:project /home/user/eorprovider/src/EorProvider.Api/EorProvider.Api.csproj`, then `dotnet run app.cs`; delete it afterwards.
**How to apply:** check these before schema changes, smoke runs and auth filters. Related: [[implementer-memory]]
- Removing/renaming a public contract member (record field, method parameter) breaks test compilation, so `dotnet build EorProvider.slnx` fails and the OpenAPI snapshot command (`UPDATE_SNAPSHOTS=1 dotnet test ...`) cannot run. Implementers may not edit tests: verify with `dotnet build src/EorProvider.Api` + `dotnet format <csproj> --verify-no-changes`, and hand the snapshot update to the test-writer.
- Dropping a query parameter is backward compatible: an `[AsParameters]` record silently ignores query keys it no longer has (no 400), so old links like `?sort=x` keep working with no extra code (#47, sort removal).
