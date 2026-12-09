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

## Sources

`references/sources.md` lists every imported site (key, way in, what is taken), site quirks, and the sites that were
checked and rejected, with the reason. Read it before adding a site, and add the new site there (both tables).

Imported, in `ADAPTERS` order: besteor, eorselect, eorcompass, eoroverview, eordirectory, employerrecords,
eorreviewhub, eorlens, eorprices, employer-of-record-io, contractor-of-record, compareor, employborderless,
employsome, capterra.

## Add a new site

1. Check `references/sources.md` first: it may have been rejected already. Probe it: `/robots.txt`, `/llms.txt`, `/llms-full.txt`, `/sitemap.xml`, `/openapi.json`, `/mcp`, `/.well-known/mcp`,
   `/wp-json/`, and "append .md" Markdown mirrors. Prefer, in order: open dataset (JSON/CSV) > MCP/API > Markdown
   mirror > JSON-LD in HTML > visible HTML. Respect `Disallow` in robots.txt.
2. Write an adapter function `def site(limit=None)` that yields `item(SOURCE, url, external_id, type, provider)` and
   register it in `ADAPTERS`. Order matters: the API keeps the first value for most scalars, so richer sources go first.
   For identity-only HTML sites, `generic_html(source, sitemap, url_pattern)` is usually enough.
3. `--dry-run` with `--limit 5`, read the JSONL, then a local trial, then production.
4. Record it in `references/sources.md` (imported table, plus any quirk) and in the adapter list above.

Useful helpers: `reviewed_org(page)` (the provider a review page is about), `redirect_target(url)` (where a
directory's "Visit website" redirect points, without following it), `generic_html(...)` (identity-only sites).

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
- **Countries**: ISO alpha-2 via `country_code()` (names from the eorselect/besteor datasets); names it cannot map are
  dropped. The API also accepts alpha-3 codes and English names (`countries[].countryCode`, `prices[].countryCode`,
  `provider.headquartersCountry`), maps them to the seeded `Countries` table and rejects an unknown country with 400.
  Per-country prices equal to a global price of the provider are collapsed (deleted) after each import.
- **Services** (`provider.services`): slugs from the seeded `Services` table: `employer-of-record`, `contractor-of-record`,
  `contractor-management`, `global-payroll`, `peo`, `visa-immigration`, `benefits-administration`, `background-checks`,
  `equipment`, `relocation`, `hris`, `compliance`. The old names (`Eor`, `ContractorOfRecord`, `ContractorManagement`,
  `GlobalPayroll`, `Peo`, `VisaSponsorship`) and the pre-#18 slug `eor` are still accepted and stored as the matching slug; anything else is a 400.
  Services are merged: an import adds services and never removes one. `prices[].service` is a separate enum
  (`Eor | ContractorOfRecord | ContractorManagement | GlobalPayroll | Peo`) and is unchanged.
- **Terms**: map the source's status words to `Charged | None | NotPublished | Offered | NotOffered`; keep the vendor's
  wording in `text` and its URL in `sourceUrl`.
- **Ratings**: only with a platform (G2, Trustpilot, Capterra), read from that platform's own page. A directory's own
  score (Compareor Score, Employsome rating) or a blended score is not imported. The API keeps one rating per
  platform per provider, so two products of one company on a platform must not both map to that company.
- Never invent a value. Leave a field out rather than guess.
