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

ASP.NET Core route `regex(...)` constraints match case-insensitively, so `/services/Employer-Of-Record` passes a `^[a-z0-9-]+$` constraint and reaches the handler; "bad format → 404" asserts only hold where the handler itself is case-sensitive (provider page DB lookup is, service page `Find` is not). Found 2026-12-09 (#18).

Renaming a slug in tests: besides quoted `"old"`, grep for derived ids (`f-service-old`, `id=\"service-old\"` in regexes) and for enum inputs that look like slugs (`Price(service: "eor")` is the `ServiceKind` enum, not the service slug: don't rename it).

"Same number everywhere" tests (e.g. EOR base price on listing, provider page, llms.txt, service page): seed a decoy that would give a different number if the wrong source were used (a price row that disagrees with `BasePriceUsd`, a cheaper row on a provider with no base price), otherwise the agreement test passes vacuously. Found 2026-12-09 (#18).

Table cells that may hold markup (e.g. as-stated text plus `<time>`): parse with `<td>((?:(?!</td>).)*)</td>` + `RegexOptions.Singleline`, then strip tags and collapse whitespace for text asserts; assert the `<time datetime=…>` markup separately with a literal `Case.Sensitive` contains. Found 2026-12-09 (#18).

Listing cells carry `data-label` since the #15 redesign: assert cell text with `Html.CellTexts(html, label)` / `Html.Slice` instead of literal `<td>` markup (class lists like `num fw-semibold` and chip spans broke every literal assert). `Html.Text` puts a space where a tag was (`$599<small>/employee/month</small>` → `$599 /employee/month`). Shouldly `string.ShouldBe` is already case-sensitive and has no `Case` overload (CS1929). The Services dropdown marks its own link `aria-current="page"` on service pages, so "no aria-current in nav" only holds off home and service pages. Found 2026-12-09 (#15).

Removing a block from a public page breaks asserts in OTHER test classes, not just the page's own tests: grep every test for the removed markup (`<dt>X</dt>`, element ids, link attrs), including admin tests that use the public page to prove output-cache eviction and "same number everywhere" regexes. Run the full suite first to list them. When a removed fact was the eviction observable, retarget to another cached page that still shows it (e.g. listing chips). Shouldly `ShouldNotContain("Not published")` also matches lead text "price is not published" unless `Case.Sensitive`. Found 2026-12-12 (#44).

`_factory.CreateClient()` follows redirects by default: when a page starts answering 301, older "returns 200 / ignored" tests keep passing against the redirect target (e.g. `/?sort=x` → `/`), and only asserts that differ between source and target (noindex on query URLs) break. Redirect asserts need `CreateClient(new() { AllowAutoRedirect = false })`; after adding a redirect, grep existing tests for the old URLs and decide which ones are now vacuous. Count title/description lengths with code (a failing pinned test), not by hand: off-by-one hand counts around the 65/160 limits are easy. Found 2026-12-19 (sort redirect, retired slug, price-first titles).
