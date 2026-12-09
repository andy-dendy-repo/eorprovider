---
name: environment
description: dotnet SDK is not on PATH in the agent shell; it lives in ~/.dotnet
metadata:
  type: feedback
---

`dotnet` is not on PATH in the agent Bash shell; prefix commands with `export PATH=$HOME/.dotnet:$PATH &&` (shell state does not persist between calls).

**Why:** first `dotnet build` failed with "command not found" on 2026-12-09.
**How to apply:** every build/test/format command.
