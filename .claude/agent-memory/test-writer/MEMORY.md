# test-writer memory

Non-obvious lessons for this agent. One line each; edit rather than duplicate.
- [Integration setup gotchas](integration_setup.md) — start Server before seeding; per-test factory; rate limit; opt-in seeds; IgnoreQueryFilters; CA1861/CA1875/CA1859; SortOrder order seeds
- [OpenAPI metadata and snapshot](openapi_metadata.md) — .Accepts<T>() causes 415 before filters; regenerate openapi.v1.json with UPDATE_SNAPSHOTS=1
- [ArchUnitNET rules](archunit_rules.md) — empty subjects fail; enums aren't Classes(); external types need Types(true); MethodCallDependency via type.Dependencies; mutate to prove
- [Environment](environment.md) — dotnet not on PATH: `export PATH=$HOME/.dotnet:$PATH`; full suite ~6 min, use 600000 ms timeout
- [Admin pages testing](admin_pages_testing.md) — antiforgery bound to user; login needs ImportApiKey; action &amp; vs &; first error only; guarded-header checks; duplicate form keys bind the first value; Age control for no-cache
- [MCP testing](mcp_testing.md) — SDK McpClient over factory HttpClient; tool errors prefixed by SDK; discover vs initialize; Allow in Content.Headers; admin server, list results wrapped, unknown tool throws
- [Razor pages testing](razor_pages_testing.md) — output cache hides late seeds; views in AspNetCoreGeneratedDocument; non-ASCII HTML-encoded; Shouldly case-insensitive; multi-line cells need whitespace-tolerant regex; route regex constraints are case-insensitive; slug renames hit derived ids; data-label cell helpers; removed markup breaks other classes; default client follows redirects
- [inotify leak and migration tests](integration_inotify_migrations.md) — ApiFactory forces polling file watcher (inotify limit 128); test data migrations via IMigrator to a mid-history target on a temp SQLite file
