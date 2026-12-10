---
name: admin-pages-testing
description: Gotchas testing the cookie-auth admin Razor pages - antiforgery token binding, redirect Location forms, tag helper attribute order, shared data protection keys, startup-failure asserts
metadata:
  type: feedback
---

Found on 2026-12-09 while writing the admin panel tests (Features/Admin, helper `tests/EorProvider.IntegrationTests/Features/Admin/AdminClient.cs`).

- Antiforgery tokens are bound to the cookie AND the user: a token read before login is rejected (400) after login. Read the token from a page rendered after signing in.
- Razor Pages validate antiforgery before the handler runs, so a POST without a token answers 400 even when the handler would return 404 (e.g. login POST with no key configured). Assert on the GET for "closed" behaviour.
- Cookie-auth challenge redirects use an absolute Location (`http://localhost/...`); `LocalRedirect` uses a relative one. Compare `PathAndQuery` (or `OriginalString` when relative).
- Tag helpers render `<option value="US" selected="selected">` (value first) and may split a checkbox's `checked="checked"` onto the next line: use a `[^>]*` regex, not a literal.
- Shouldly `string.ShouldBe` has no `Case` overload (it is ordinal already); only `ShouldContain`/`ShouldNotContain` need `Case.Sensitive`.
- To test a cookie across app instances (key rotation), give both factories the same `DataProtection:KeysPath` temp dir and send the cookie by hand; include a same-key control test so the rejection test isn't vacuous.
- Invalid startup config: `Should.Throw<InvalidOperationException>(() => _ = factory.Server)` gets the original exception (not wrapped).
- An `https://localhost` client `BaseAddress` makes TestServer requests HTTPS, which is how to check `Secure` cookies.

- The admin login key is `Import:ApiKey`: a factory with `AdminPath` but no `ImportApiKey` answers 404 on the login page, so `SignedInAsync` fails inside `TokenAsync`. Set both.
- Form tag helper `action`: literal markup with `?a=1&b=2` renders a raw `&`; an action built in a C# string (`action="@formAction"`) is HTML-encoded (`&amp;`). Assert whichever the view uses.
- `asp-validation-for` shows only the first error of a field; when a handler adds two (e.g. length + unknown value), the page shows the first only. Pick inputs that trigger one error, or assert the first.
- Guarded admin URLs (Swagger UI, admin.json): check headers on the anonymous redirect AND the signed-in 200 separately; middleware order (guard after `UseAuthorization`, Swagger UI writing its own `Cache-Control`) breaks one without the other (found 2026-12-10).

**Why:** each one caused a false failure or a vacuous test on the first run.
**How to apply:** any test of admin pages, forms, cookies or config validation. Related: [[integration-setup-gotchas]], [[razor-pages-testing]]

Public forms (contact form, 2026-12-10): a "valid form" helper that already contains a field (e.g. empty honeypot `website`) plus an appended second value for the same name sends both; model binding takes the FIRST value, so the honeypot looked empty and the test failed as if the product saved spam. Override fields in the dictionary, never append a duplicate key. Rate-limit buckets are per app instance, so a per-test `ApiFactory` already isolates them; `CF-Connecting-IP` only matters inside one test. Prove "not output-cached" (no `Age`) with a control: a cached public page (`/about`) requested twice does have `Age`.
