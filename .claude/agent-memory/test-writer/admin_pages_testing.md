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

**Why:** each one caused a false failure or a vacuous test on the first run.
**How to apply:** any test of admin pages, forms, cookies or config validation. Related: [[integration-setup-gotchas]], [[razor-pages-testing]]
