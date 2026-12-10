---
name: archunit-rules
description: ArchUnitNET 0.13 behaviour in ArchTests - empty subject sets fail, enums are not Classes(), method-call detection API, how to prove a rule can fail
metadata:
  type: feedback
---

ArchUnitNET (xUnitV3 package used here) fails a rule whose `That()` subject set is empty ("Types that reside in namespace ... failed"), so a namespace-regex typo can't make a rule pass silently. No extra "namespace has types" assertion needed.

**Why:** checked on 2026-12-09 by pointing the new Domain rule at a namespace that doesn't exist. The rule failed.

**How to apply:** to prove a new rule can fail without editing `src/`, temporarily change the subject const in the test (for example, make it the same as a forbidden namespace, or a namespace that doesn't exist), run `dotnet test --project tests/EorProvider.ArchTests`, see it fail, then restore it from a `/tmp` backup copy.

More 0.13.5 quirks (found 2026-12-09 adding the shared ArchFixture rules):
- Enums are their own kind (`Enum`), not `Class`: `Classes().That()...AreEnums()` is always empty, and `Classes()` in a namespace already means "non-enum classes". Use `Types()` when a guard needs enums too.
- `IType` has no `GetMethodCallDependencies()` (that is on `IMember`); use `type.Dependencies.OfType<MethodCallDependency>()`. It does include calls made inside async methods and lambdas (proved by finding `AsNoTracking` in slices).
- `HasNoViolations()` is also false for an empty subject set, so a "rule must have violations" guard must also assert `GetObjects(...)` is non-empty.
- `DoNotHaveFullName` takes one string; for a list use `DoNotHaveFullNameMatching` with an escaped alternation.
- `Types()` / `Classes()` only cover the loaded app assembly. A rule like `NotDependOnAny(Types().That().ResideInNamespaceMatching("^Microsoft\\.EntityFrameworkCore..."))` silently passes, because framework types are only *referenced*. Use `Types(true)` (includeReferenced) for external namespaces, and guard it with `HasNoViolations(...).ShouldBeFalse()` on a subject known to use the framework (Infrastructure.Database -> EF Core, Infrastructure.Web -> ASP.NET Core). Found 2026-12-10: the old Domain->EF Core clause had been vacuous.
