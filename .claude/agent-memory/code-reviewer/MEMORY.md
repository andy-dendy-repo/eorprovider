# code-reviewer memory

Non-obvious lessons for this agent. One line each; edit rather than duplicate.

- [Review lessons](review_lessons.md) — SQLite rebuilds/FK checks; accepted import + arch decisions; alias merges; country price collapse; deploy secrets; output-cache keys; setup.sh errexit gaps; consent.js state transitions; env-file values; admin path leaks to GA; ReservedSegments vs deploy.yml; MCP body size/log noise; #17 provider page cleanup decisions + AsStated in price groups; legacy-DB migration check recipe; hidden filter keys without controls; #18 service page decisions; Domain-rules refactor + EntityClasses scope; #15 redesign checks (stats source, sticky header, stacked tables); #20 contact form decisions + public form checklist; filters.js multi-select submit paths; #25 public order (SortOrder, llms.txt, stale skill docs); #53 old-URL 301s + vacuous redirect-followed tests
- [Admin API + visibility checks](admin_visibility_checks.md) — key guard is metadata-based (fails open off-group); SourceItems unfiltered; IgnoreQueryFilters on ExecuteDelete; live probe recipe; admin MCP tool split (#45)
