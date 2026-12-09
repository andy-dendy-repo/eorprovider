# test-writer memory

Non-obvious lessons for this agent. One line each; edit rather than duplicate.
- [Integration setup gotchas](integration_setup.md) — start Server before seeding; per-test factory; always UseSetting config keys; API rate limit shares one bucket; never grow shared SiteSeed, add opt-in seeds
- [OpenAPI metadata and snapshot](openapi_metadata.md) — .Accepts<T>() causes 415 before filters; regenerate openapi.v1.json with UPDATE_SNAPSHOTS=1
- [ArchUnitNET rules](archunit_rules.md) — empty subjects fail; enums aren't Classes(); MethodCallDependency via type.Dependencies; mutate to prove
- [Environment](environment.md) — dotnet not on PATH: `export PATH=$HOME/.dotnet:$PATH` in every command
- [Admin pages testing](admin_pages_testing.md) — antiforgery token bound to user; 400 before handler; absolute challenge Location; option attr order
- [MCP testing](mcp_testing.md) — SDK McpClient over factory HttpClient; tool errors prefixed by SDK; discover vs initialize; Allow in Content.Headers
- [Razor pages testing](razor_pages_testing.md) — output cache hides late seeds; views in AspNetCoreGeneratedDocument; non-ASCII HTML-encoded; Shouldly case-insensitive; multi-line cells need whitespace-tolerant regex; route regex constraints are case-insensitive; slug renames hit derived ids; data-label cell helpers
- [inotify leak and migration tests](integration_inotify_migrations.md) — ApiFactory forces polling file watcher (inotify limit 128); test data migrations via IMigrator to a mid-history target on a temp SQLite file
