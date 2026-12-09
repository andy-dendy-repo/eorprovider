---
name: archunit-rules
description: ArchUnitNET behaviour in ArchTests - empty subject sets fail by default; how to prove a new rule can fail without touching src
metadata:
  type: feedback
---

ArchUnitNET (xUnitV3 package used here) fails a rule whose `That()` subject set is empty ("Types that reside in namespace ... failed"), so a namespace-regex typo can't make a rule pass silently. No extra "namespace has types" assertion needed.

**Why:** checked on 2026-12-09 by pointing the new Domain rule at a namespace that doesn't exist. The rule failed.

**How to apply:** to prove a new rule can fail without editing `src/`, temporarily change the subject const in the test (for example, make it the same as a forbidden namespace, or a namespace that doesn't exist), run `dotnet test --project tests/EorProvider.ArchTests`, see it fail, then restore it from a `/tmp` backup copy.
