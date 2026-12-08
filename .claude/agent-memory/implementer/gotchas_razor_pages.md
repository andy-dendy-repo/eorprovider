---
name: gotchas-razor-pages
description: Razor Pages / output cache / JSON-LD gotchas hit while building the public pages (route regex escaping, ld+json encoding, directive name clashes, cache in tests)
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

**How to apply:** check before writing Razor pages or page tests. Related: [[gotchas-dotnet-env]]
