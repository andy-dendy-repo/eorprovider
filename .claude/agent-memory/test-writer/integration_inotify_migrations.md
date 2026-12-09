---
name: integration-inotify-and-migration-tests
description: inotify instance leak across ApiFactory hosts (fixed with polling watcher in ApiFactory); how to test a data migration from a mid-history schema
metadata:
  type: feedback
---

Every ApiFactory host leaves its file watchers' inotify instances open after dispose; the count grows linearly over a run and at the Linux per-user limit (128) requests fail with `IOException: The configured user limit (128) on the number of inotify instances has been reached` (seen 2026-12-09 as 2 deterministic ProviderPageTests failures once the suite passed ~580 integration tests). `ApiFactory`'s static constructor now sets `DOTNET_USE_POLLING_FILE_WATCHER=true`; keep it. To diagnose, sample `ls -l /proc/<pid>/fd | grep -c inotify` for the test process during a run.

Data migration tests (`Infrastructure/Database/ProviderServicesMigrationTests.cs`): no ApiFactory; build `AppDbContext` on a temp SQLite file (`Pooling=False` so it can be deleted), `db.GetService<IMigrator>().MigrateAsync("<id>_<Name>")` to the migration before the change, insert legacy rows with `ExecuteSqlAsync` (the entity no longer has the old column), then `db.Database.MigrateAsync()`. Assert the premise (old column exists) so the test can't pass vacuously. Read columns with `SqlQuery<string>($"SELECT name AS Value FROM pragma_table_info('T')")`.

**Why:** the inotify failure looks like a product bug in random page tests but is test-infra exhaustion; the migration pattern isn't in any other test.
**How to apply:** suite-wide IOException/inotify failures, or any migration that copies data. Related: [[integration-setup-gotchas]]
