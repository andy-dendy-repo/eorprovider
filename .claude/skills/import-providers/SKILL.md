---
name: import-providers
description: Import or refresh EOR providers from directory websites (besteor.co, eorselect.com, eoroverview.com and similar) into eorprovider through PUT /api/import/items. Use when asked to import, refresh or add a source of providers.
---

# Import providers from directory sites

The importer is `scripts/import_providers.py` (Python 3, standard library only). It has one adapter per site; each
adapter turns the site's data into the body of `PUT /api/import/items` (`UpsertSourceItemRequest`). The API does the
rest: it versions each source item by content hash, matches providers by alias, merges facts by natural key and
recomputes `BasePriceUsd` and `CountriesCovered`.

## Run it

```bash
S=.claude/skills/import-providers/scripts/import_providers.py
python3 -I $S --list                                        # adapters, in import order
python3 -I $S --source eorselect --limit 5 --dry-run /tmp/eorselect.jsonl   # look at the bodies first
python3 -I $S --source all --api http://localhost:5080      # local trial (needs Import__ApiKey on the app)
python3 -I $S --source all --api https://eorprovider.com    # production
```

- Key: env `X_IMPORT_KEY` (also read: `X_Import_Key`, `IMPORT_API_KEY`), sent as header `X-Import-Key`. Never print it.
- Fetches are cached in `/tmp/eor-import-cache` (set `EOR_IMPORT_CACHE`); delete it to re-fetch.
- Re-running is safe: unchanged items come back `unchanged`, changed ones get a new version.
- `--api` is required (no default), so a local trial never writes to production by accident.
- The output is JSON with counts per source (`created`, `changed`, `unchanged`, `failed`) and distinct providers touched.
  Report those numbers. Exit code 1 means some PUTs failed; each `FAILED` line in stderr carries the API's message.
- URLs that robots.txt disallows for the importer's user agent are skipped and logged.
- Before production, do a local trial: `ConnectionStrings__Default="Data Source=/tmp/x.db" Import__ApiKey=k dotnet run --project src/EorProvider.Api`,
  run `--source all` against it, then look for duplicates (same website host, names that differ only by suffix).

## Sources (checked 2026-12-08)

| Key | Site | Way in | Data |
|---|---|---|---|
| besteor | besteor.co | `/data/eor-providers.json` + `/data/eor-fees-by-country.json` (CC BY 4.0) | price with USD figure, fees/terms, countries, owned entities |
| eorselect | eorselect.com | `/data/providers.csv` + profile `.md` mirror | website, HQ, founded, services, every plan |
| eorcompass | eorcompass.com | `/eor/eor-pricing-index.csv` (also an MCP server at `/mcp`) | EOR + contractor price, coverage |
| eoroverview | eoroverview.com | `/sitemap-markdown.xml` → `/providers/*.md` | website, HQ, countries, pricing table |
| eordirectory | employerofrecord.directory | `/eor-sitemap.xml` → `/provider/*` HTML (slow, 30–60 s) | name, website, founded |
| employerrecords | employerrecords.com | WordPress `/wp-json/wp/v2/products` + page JSON-LD | name, website |
| eorreviewhub, eorlens, eorprices, employer-of-record-io, contractor-of-record | | sitemap or listing page → JSON-LD | name, website |

eorhq.com was down ("back in early 2027"). eorreviewhub.com drops browser-like user agents over HTTP/2; urllib's
plain agent over HTTP/1.1 works.

## Add a new site

1. Probe it: `/robots.txt`, `/llms.txt`, `/llms-full.txt`, `/sitemap.xml`, `/openapi.json`, `/mcp`, `/.well-known/mcp`,
   `/wp-json/`, and "append .md" Markdown mirrors. Prefer, in order: open dataset (JSON/CSV) > MCP/API > Markdown
   mirror > JSON-LD in HTML > visible HTML. Respect `Disallow` in robots.txt.
2. Write an adapter function `def site(limit=None)` that yields `item(SOURCE, url, external_id, type, provider)` and
   register it in `ADAPTERS`. Order matters: the API keeps the first value for most scalars, so richer sources go first.
   For identity-only HTML sites, `generic_html(source, sitemap, url_pattern)` is usually enough.
3. `--dry-run` with `--limit 5`, read the JSONL, then a local trial, then production.

## Mapping rules (keep imports consistent)

- **Source**: stable `key` (lower-case, never renamed: it is the identity), `format` = JsonDataset | Csv | Markdown | Html,
  `license` when the site states one. `url` = the provider's page on that site (dataset rows: the profile URL, or
  `<file url>#<slug>`); `type` = DatasetRecord for dataset rows, ProviderProfile for pages. A row that appears twice
  in a sitemap comes back `unchanged`, which is fine.
- **Name**: `clean_name()` (no "(formerly …)", no corporate suffix, no " - Employer of Record …" tail).
  **Aliases**: always `aliases_for(raw_name, website)`: raw name, clean name, punctuation-free form, name without a
  trailing "EOR", "formerly/now" names, short parentheticals and the website's domain. The API matches providers only
  by exact normalized alias, so aliases are what merges sources, and one shared generic alias merges two unrelated
  providers. `is_generic()` drops stop words (`GENERIC_ALIASES`: eor, global, peo, payroll, usa, …), country names
  and anything under 3 characters; extend the stop list rather than work around it.
- After a big import, look for wrong merges: providers whose source item slugs look unrelated, and aliases that are
  generic words. The API has no endpoint to split a provider or delete an alias yet.
- **Website**: the vendor's root (`website_of`), never a link back to the directory, LinkedIn or a review platform.
- **Prices**: only from structured data with a stated unit (per employee per month, per contractor per month). Never
  from review-page JSON-LD offers or prose. `amountMinor` + `currency` as stated; `amountUsdMinor` from the source's own
  USD figure when it has one, else the ECB reference rate (`usd_minor`). No amount → `QuoteOnly`; site says not
  published → `NotDisclosed`. `plan` keeps the vendor's plan name, so several plans can coexist.
- **Countries**: ISO alpha-2 via `country_code()` (names from the eorselect/besteor datasets); unknown names are dropped.
- **Terms**: map the source's status words to `Charged | None | NotPublished | Offered | NotOffered`; keep the vendor's
  wording in `text` and its URL in `sourceUrl`.
- **Ratings**: only with a platform (G2, Trustpilot, Capterra). Blended scores are not imported.
- Never invent a value. Leave a field out rather than guess.
