---
name: razor-pages-testing
description: Gotchas when testing the public Razor pages and SEO files - output cache, compiled view namespace, non-ASCII HTML-encoded, Shouldly case-insensitive string asserts
metadata:
  type: feedback
---

Public pages, /robots.txt, /sitemap.xml and /llms.txt are output-cached (10 min, tag "providers"); only the import PUT evicts. Seed in `InitializeAsync` before any request; a direct DB write after the first GET stays invisible. That same fact is the way to prove caching is on, so an "import evicts cache" test is not vacuous (pair it with a "direct write still serves cached" test).

Compiled `.cshtml` views live in namespace `AspNetCoreGeneratedDocument` (class names like `Features_Providers_GetProvider_ProviderPage`), not in the slice namespace, so namespace-based ArchUnitNET slice rules miss page markup. Match them with `HaveFullNameMatching("^AspNetCoreGeneratedDocument\\.Features_<Area>_<Slice>_")`.

Razor's default HtmlEncoder escapes non-ASCII ("Åland" renders as `&#xC5;land`, ’ as `&#x2019;`): `WebUtility.HtmlDecode` the page before asserting names.

Shouldly `string.ShouldContain/ShouldNotContain` is case-insensitive by default; pass `Case.Sensitive` when case matters. The listing page also links providers in its FAQ, so "row not shown" asserts must be scoped to the `<table>` slice of the HTML.

Cell markup with Razor control flow (`@if` inside `<td>`) renders the text on its own indented line, so literal `<td>Name</td>` asserts break on a pure markup refactor. Match cells with a whitespace-tolerant regex (`<td>\s*Name\s*</td>`) and scope "absent" asserts to a section slice (`id="pricing"` up to `</section>`). Found 2026-12-09 (issue #17 price grouping).

**Why:** found while writing the Razor pages tests on 2026-12-08; each one caused a false failure or would have hidden a gap.
**How to apply:** any new page, SEO endpoint or arch rule touching views. Related: [[integration-setup-gotchas]]

Repeated query keys (`service=a&service=b`) reach minimal-API `string` parameters and `Request.Query[key].ToString()` joined with commas, so parser unit tests can feed `"a,b"`; still cover the repeated form once through HTTP. Found 2026-12-09 (issue #16).
