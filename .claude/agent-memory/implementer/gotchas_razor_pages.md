---
name: gotchas-razor-pages
description: Razor Pages / output cache / JSON-LD gotchas hit while building the public pages (route regex escaping, ld+json encoding, directive name clashes, cache in tests, NeverOutputCache marker, 303 redirects)
metadata:
  type: project
---

- `@page "/x/{slug:regex(...)}"`: do NOT double `[`/`]` in the regex (`[[a-z]]` builds fine but every request 404s). Single brackets work; only `{`/`}` need doubling.
- `<script type="application/ld+json">` in a .cshtml gets `+` rendered as `&#x2B;` (the URL-resolution tag helper re-renders script attributes). Write `<!script ...>...</!script>` to opt out.
- In .cshtml, don't name loop variables `model` or `page` (`@model`/`@page` parse as directives → RZ2001/RZ2005). A PageModel method named `Url(...)` hides `PageModel.Url` (CS0108, error).
- Inside a Razor code block (`else { <p/> ... }`), a nested `@if`/`@foreach` after markup is an error; drop the `@`.
- System.Text.Json `DefaultIgnoreCondition = WhenWritingNull` does not drop null *dictionary values*; JSON-LD built from `Dictionary<string, object?>` must skip nulls itself (see `Infrastructure/Web/JsonLd.Node`).
- Pages and SEO endpoints are output-cached 10 min (tag evicted only by the import PUT). Integration tests that seed the DB directly and re-request the same URL get the stale cached page; use a fresh `ApiFactory` or another query string.
- Output-cache smoke check: second request shows an `Age:` header.

- Status code pages re-execute keeps the HTTP method: a POST error (429, 404) re-executed to `/not-found` ran that page's antiforgery check and became 400. `UseSiteStatusCodePages` now re-executes GET/HEAD only; keep it that way.
- Admin pages: relative `@page "x"` gives selector template `Admin/Slice/XxxPage/x` (PageRouteModel has no RouteTemplate property); `AdminSetup` strips that prefix. `[EnableRateLimiting]` on a PageModel does reach endpoint metadata; `MapRazorPages().Finally(...)` also runs for the lazily compiled page endpoints (metadata has `CompiledPageActionDescriptor`).
- Debug endpoint metadata with a temporary `app.Use` before `UseRateLimiter` printing `ctx.GetEndpoint()?.Metadata` types; revert after.
- Smoke-testing rate limits: send `-H "CF-Connecting-IP: 1.2.3.4"` to get a fresh partition. Env var names with dots need `env Name.With.Dots=v cmd` in bash.
- A non-2xx GET/HEAD outside `/api` with an *empty body* is re-executed as the HTML not-found page (keeps the status). Plain endpoints that return e.g. 405 should return a text body.
- Adding a page or sitemap URL breaks guard tests with hard-coded lists (`ArchTests.RazorPagesTests.SliceViews_AreFoundForEveryPage`, `SeoFilesTests.Sitemap_*` loc lists). Expected; flag them for the test-writer.
- Mixing text and markup in a cell inside a code block: wrap in `<text>...</text>`; `@:` only works at line start. Adding markup (e.g. `<time>`) to a table cell breaks integration tests that parse cells with `[^<]*` regexes; flag them.
- Visual check of pages: `/usr/bin/google-chrome --headless=new --no-sandbox --hide-scrollbars --window-size=W,H --screenshot=/tmp/x.png URL`, then Read the PNG. Serve via `dotnet bin/Debug/net10.0/EorProvider.Api.dll --urls http://localhost:5091` from the project dir (skips launchSettings, so 5080 can stay busy); restart it after CSS edits (pages are output-cached with the old `?v=` hash).
- HTML-asserting integration tests pin exact markup: `<nav aria-label="Main">` (regex, no extra attrs), `<a class="site-nav-link" href="/developers">`, `<label class="form-check-label" for=...>`, bare `<td>`/`<tr>` in listing rows. Keep attribute order or flag the tests.
- `Context` is not available in Razor *Page* views (CS0103); use `ViewContext.HttpContext` (works in pages and partials).
- ModelState keys are case-insensitive: handler errors keyed camelCase (`sourceUrl`) copied as `Input.sourceUrl` show under `asp-validation-for="Input.SourceUrl"`. Keys with no property (route keys like `countryCode`) need `@Html.ValidationMessage("Input.countryCode")`.
- Non-nullable reference properties on a `[BindProperty]` model are implicitly `[Required]` in MVC; keep form/JSON input records all-nullable (`string?`, `List<string>?`) when the handler owns validation. Unchecked checkboxes post nothing (list stays null).
- Output cache exclusion is a marker: `[NeverOutputCache]` on a PageModel (Infrastructure/Web) + `WebSetup.NeverCacheMarkedPages` Finally; admin pages get it via `PageApplicationModel.EndpointMetadata.Add(...)` in AdminSetup's folder convention (works for lazily compiled pages too). Smoke the exclusion on a page *without* a form: antiforgery's Set-Cookie already stops caching, so a form page shows no `Age:` either way.
- 303 from a page handler: `Response.Headers.Location = url; return StatusCode(303);` (RedirectResult only does 301/302/307/308). Trim-then-validate input: `Input.Trim(); ModelState.Clear(); TryValidateModel(Input, nameof(Input));`.
- Redirects from page handlers that keep the query: `Request.Query` groups repeated keys (order lost); iterate `new QueryStringEnumerable(Request.QueryString.Value)` + `QueryBuilder` to keep the original order. The site output-cache policy (builder includes DefaultPolicy) only stores 200s, so 301s from cached pages are never cached (smoke: no `Age:` on repeat).
**How to apply:** check before writing Razor pages or page tests. Related: [[gotchas-dotnet-env]]
