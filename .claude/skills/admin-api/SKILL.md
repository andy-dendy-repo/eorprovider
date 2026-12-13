---
name: admin-api
description: Read or change eorprovider data through the admin API (provider core fields, visibility, services, prices, countries, terms, ratings, aliases). Use when asked to hide/show, fix, add or delete provider data on eorprovider.com or a local app.
---

# Use the admin API

Admin endpoints live under `/api/admin/providers` and are listed only in the **admin OpenAPI document**, not in the
public `/swagger`. The same actions are tools on the **admin MCP server** `/api/admin/mcp` (`admin_*`, same key); for
adding, researching and rechecking providers follow the `provider-data` skill. Never run an import script unless Andrii
explicitly asks.

## Key and base URL

- Key: env `X_IMPORT_KEY` (also read: `X_Import_Key`, `IMPORT_API_KEY`), sent as header `X-Import-Key` or
  `Authorization: Bearer <key>`. It is the same key as the import (`Import:ApiKey` on the app). Never print it or put it
  in a file.
- Base URL: `https://eorprovider.com` (production) or `http://localhost:5080` (local:
  `Import__ApiKey=k dotnet run --project src/EorProvider.Api`).
- No key configured on the app → 404; wrong or missing key → 401.

## Start by fetching the contract

```bash
KEY="${X_IMPORT_KEY:-${X_Import_Key:-$IMPORT_API_KEY}}"
API=https://eorprovider.com
curl -sf -H "X-Import-Key: $KEY" $API/api/admin/openapi.json > /tmp/admin-openapi.json
```

Read the schemas there before writing a body; it is the source of truth. People use the same document in the
Swagger UI at `/{Admin:Path}/swagger` after logging in to the admin panel (the path is a secret; agents use the JSON).

## Resources (one small endpoint per action; there is no bulk update)

| Resource | Routes (prefix `/api/admin/providers`) |
|---|---|
| Providers (core fields only) | `GET ?q=&page=`, `GET /{id}`, `POST /`, `PUT /{id}`, `DELETE /{id}` |
| Visibility | `PATCH /{id}/visibility` `{"isVisible": false}` |
| Services | `GET /{id}/services`, `PUT /{id}/services` `{"services": ["employer-of-record", ...]}` (replaces the set) |
| Prices | `GET /{id}/prices`, `POST /{id}/prices`, `PUT /{id}/prices/{priceId}`, `DELETE /{id}/prices/{priceId}` |
| Countries | `GET /{id}/countries`, `PUT /{id}/countries/{code}` (upsert), `DELETE /{id}/countries/{code}` |
| Terms | `GET /{id}/terms`, `PUT /{id}/terms/{kind}` (upsert), `DELETE /{id}/terms/{kind}` |
| Ratings | `GET /{id}/ratings`, `PUT /{id}/ratings/{platform}` (upsert), `DELETE /{id}/ratings/{platform}` |
| Aliases | `GET /{id}/aliases`, `POST /{id}/aliases`, `DELETE /{id}/aliases/{aliasId}` |

- Find a provider's id: `GET /api/admin/providers?q=deel`.
- Enum values are names, case-insensitive (`Eor`, `Published`, `OwnedEntity`, `G2`, `SetupFee`); money is in minor units.
- PUT replaces the whole record (provider core fields, and the country/term/rating upserts): a field left out becomes null.
  GET first, change the fields, then PUT everything back.
- Core fields include `sortOrder` (0 to 10000 or null): the provider's position in every public list (lower first, null
  last, then name). It is admin-only and never public; a PUT without it clears it.
- Core fields include `description` (plain text, paragraphs split by a blank line, max 2000 chars): shown under the name
  on the provider page instead of the template sentence; not in the public API. A PUT without it clears it. How to
  write it: `provider-data` skill.
- Errors are `400` ValidationProblem with field keys; unknown provider or row is `404`.
- Facts written here are manual (`sourceItemId: null`): later imports never overwrite them.
- A hidden provider (`isVisible: false`) disappears from every public surface (API, pages, sitemap, llms.txt, MCP);
  admin endpoints and the import still see it.

## Examples

```bash
H=(-H "X-Import-Key: $KEY" -H "Content-Type: application/json")
curl -s "${H[@]}" -X PATCH $API/api/admin/providers/12/visibility -d '{"isVisible":false}'
curl -s "${H[@]}" -X POST  $API/api/admin/providers/12/prices \
  -d '{"service":"Eor","status":"Published","amountMinor":59900,"currency":"USD","amountUsdMinor":59900,"isStartingPrice":true,"sourceUrl":"https://example.com/pricing"}'
curl -s "${H[@]}" -X PUT   $API/api/admin/providers/12/countries/DE -d '{"coverage":"OwnedEntity"}'
curl -s "${H[@]}" -X PUT   $API/api/admin/providers/12/services -d '{"services":["employer-of-record"]}'
```

Before a production write, say what will change and get the user's OK; deletes cannot be undone.
