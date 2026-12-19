---
name: environment
description: dotnet SDK is not on PATH in the agent shell; it lives in ~/.dotnet
metadata:
  type: feedback
---

`dotnet` is not on PATH in the agent Bash shell; prefix commands with `export PATH=$HOME/.dotnet:$PATH &&` (shell state does not persist between calls).

**Why:** first `dotnet build` failed with "command not found" on 2026-12-09.
**How to apply:** every build/test/format command.

The full `dotnet test --solution EorProvider.slnx` run takes about 6 minutes (2,500 tests, 2026-12-19): pass `timeout: 600000` to Bash, and iterate with `--project` / `--filter-method` first.
