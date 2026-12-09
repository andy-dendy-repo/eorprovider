# test-writer memory

Non-obvious lessons for this agent. One line each; edit rather than duplicate.
- [Integration setup gotchas](integration_setup.md) — start Server before seeding; per-test factory; always UseSetting config keys
- [OpenAPI metadata changes routing](openapi_metadata.md) — .Accepts<T>() causes 415 before filters; run full suite on docs changes
- [ArchUnitNET rules](archunit_rules.md) — empty subject set fails by default; mutate test const to prove a rule can fail
- [Razor pages testing](razor_pages_testing.md) — output cache hides late seeds; views in AspNetCoreGeneratedDocument ns; Shouldly strings case-insensitive
