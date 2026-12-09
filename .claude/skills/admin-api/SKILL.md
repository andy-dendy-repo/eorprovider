---
name: admin-api
description: Read or change eorprovider providers, their facts (countries, prices, terms, ratings, aliases) or their visibility through the key-protected admin API under /api/admin. Use when asked to fix, add, hide, show or delete a provider or one of its facts on eorprovider.com (or a local copy), outside a bulk import.
---

# Admin API

The admin API edits the same data as the admin panel, one provider or fact at a time. Bulk loading from directory
sites is the `import-providers` skill instead.

## Connect

- Base URL: production `https://eorprovider.com`; local `http://localhost:5080` (start the app with `Import__ApiKey=<key>`,
  and a throwaway DB: `ConnectionStrings__Default="Data Source=/tmp/x.db"`).
- Key: env `X_IMPORT_KEY` (also read: `X_Import_Key`, `IMPORT_API_KEY`), sent as header `X-Import-Key`. **Never print it**
  (no `echo`, no `set -x`, no key in output or commit). Missing/wrong key: 401. No key configured on the app: 404.
- First step, every session: fetch the admin OpenAPI document and read it. It is the contract (fields, enums, status codes).

```bash
KEY="${X_IMPORT_KEY:-${X_Import_Key:-$IMPORT_API_KEY}}"
API=https://eorprovider.com
curl -sf -H "X-Import-Key: $KEY" "$API/api/admin/openapi.json" > /tmp/admin-openapi.json
curl -sf -H "X-Import-Key: $KEY" "$API/api/admin/providers?q=deel"          # find the provider id
curl -sf -H "X-Import-Key: $KEY" "$API/api/admin/providers/42"              # everything about it
```

Bodies are JSON (`Content-Type: application/json`); enum values are kebab-case (`owned-entities`, `fx-markup`,
`quote-only`, `g2`). Invalid input: 400 validation problem with `errors` per field. Responses are `no-store`.

## Endpoints (all under `/api/admin`)

| Method | Path | What |
| --- | --- | --- |
| GET | `/providers?q=&page=` | list, 50 per page, hidden included (`isVisible`) |
| GET | `/providers/{id}` | core fields, services, `isVisible`, every fact with `id` and `manual`, aliases, sources (read-only) |
| POST | `/providers` | create (visible); 201 + Location |
| PUT | `/providers/{id}` | replace core fields and services: send **every** field (omitted = cleared) |
| PATCH | `/providers/{id}/visibility` | `{"isVisible": false}` hides from all public pages, API, MCP, SEO files; 204 |
| DELETE | `/providers/{id}` | delete permanently (facts and aliases too); 204 |
| PUT / DELETE | `/providers/{id}/countries/{code}` | one country fact (`coverage`, `legalEntityName`, `sourceUrl`, `verifiedOn`) |
| PUT / DELETE | `/providers/{id}/terms/{kind}` | one term (`status`, `text`, `sourceUrl`, `verifiedOn`) |
| PUT / DELETE | `/providers/{id}/ratings/{platform}` | one rating (`score`, `scale`, `reviewCount`, `sourceUrl`, `verifiedOn`) |
| POST | `/providers/{id}/prices` | add a price; 201 |
| PUT / DELETE | `/providers/{id}/prices/{priceId}` | replace / remove one price (`amount` in major units + `currency`) |
| POST / DELETE | `/providers/{id}/aliases`, `/providers/{id}/aliases/{aliasId}` | add (409 if any provider has it) / remove |
| GET | `/openapi.json` | the admin OpenAPI document |

The import (`PUT /api/import/items`) is in the same document.

## Rules that matter

- **Manual beats import.** A fact written here becomes `manual: true` (no source item); imports never overwrite it. Facts
  with `manual: false` came from an import and the next import of that source page may change them.
- Deleting an imported fact (or alias) is undone by the next import of its source page. To keep a correction, PUT the
  right value (it becomes manual) instead of deleting.
- Fact edits do not recompute `basePriceUsd` ("EOR from") or `countriesCovered`: they are core fields, change them with
  PUT `/providers/{id}` (and an import may recompute `basePriceUsd` later).
- One price per service, country and plan; a second one is a 400 that names the existing price id: PUT that one.
- Every write moves the provider's `updatedAt` (public "data updated" date) and refreshes the public pages at once.

## Safe habits

- GET before every PUT or DELETE; PUT the GET values with your change, never a partial body.
- When unsure whether to delete a provider, PATCH `visibility` to `false` instead: reversible, and imports still match it.
- Do a local trial for anything bulk-like (many PUTs), then production.
- Report what changed: provider id, endpoint, old and new value.

## In the browser

After logging in to the admin panel (`/{Admin:Path}/login`), `/{Admin:Path}/swagger` shows this API in Swagger UI;
click Authorize, paste the key, then Try it out. The panel's provider page links to the same facts as forms.
