---
name: provider-data
description: Add, research, update or recheck EOR provider data on eorprovider.com (core fields and description, services, prices, countries, terms, ratings, aliases) through the admin MCP server or the admin API. Use when asked to add a provider, fill in or refresh a provider's data from its website, compare our data with the provider's site, or set up scheduled rechecks.
---

# Provider data

**Never run any import script** (the old `import_providers.py` or any other bulk importer) unless Andrii explicitly
asks for it. Providers are added and updated one at a time through the admin MCP server or the admin API.

## Write paths

- **Admin MCP** (preferred): `https://eorprovider.com/api/admin/mcp` (local: `http://localhost:5080/api/admin/mcp`),
  Streamable HTTP, header `Authorization: Bearer <key>` (or `X-Import-Key: <key>`). The key is `Import:ApiKey`
  (GitHub secret `IMPORT_API_KEY`); never print it or put it in a file or URL. No key on the app → 404, wrong key → 401.
  The public `/mcp` has none of these tools.
- **Admin API**: same actions over REST under `/api/admin/providers`, see the `admin-api` skill.

### Connect Claude (web, desktop, scheduled tasks)

Settings > Connectors > Add custom connector: URL `https://eorprovider.com/api/admin/mcp`, Request headers:
`Authorization` = `Bearer <key>`. For unattended scheduled tasks, open the connector's tool permissions and set the
read and non-delete write tools to **Always allow** (keep the `admin_delete_*` tools on approval); otherwise the run
stops at the first approval prompt.
Claude Code: add the same URL and header to `.mcp.json` (type `http`), with the key from an env variable.

## Tools (one resource per call; `providerId` from `admin_list_providers`)

| Read | Write |
|---|---|
| `admin_list_providers` (search, page) | `admin_create_provider`, `admin_update_provider` (full replace), `admin_delete_provider` |
| `admin_get_provider` | `admin_set_provider_visibility` (`isVisible`) |
| `admin_get_services` | `admin_set_services` (replaces the set) |
| `admin_list_prices` | `admin_add_price`, `admin_update_price` (full replace), `admin_delete_price` |
| `admin_list_countries` | `admin_set_country` (upsert by code), `admin_delete_country` |
| `admin_list_terms` | `admin_set_term` (upsert by kind), `admin_delete_term` |
| `admin_list_ratings` | `admin_set_rating` (upsert by platform), `admin_delete_rating` |
| `admin_list_aliases` | `admin_add_alias`, `admin_delete_alias` |

Errors come back as tool errors with `field: message` lines; fix the field and retry. Every write is live at once.

## What to collect and where it goes

Only facts the provider publishes, each with the **source URL of the page that states it** and `verifiedOn`
(today, `yyyy-MM-dd`). Never estimate; leave unknown values empty.

- **Core fields** (`admin_get_provider` / `admin_update_provider`): `name`, `slug` (lowercase-hyphen, the page URL),
  `website`, `description`, `basePriceUsd` (whole USD "EOR from" per employee-month), `countriesCovered` (their claim),
  `foundedYear`, `headquartersCountry` (ISO alpha-2), `entityModel` (`Unknown`, `OwnedEntities`, `Partner`, `Hybrid`,
  `Aggregator`), `ownedEntities`, `sortOrder` (editor's list position; keep what is stored). **Update is a full
  replace**: get the record first and send every field back, or the missing ones become null.
- **Services**: slugs `employer-of-record`, `contractor-of-record`, `contractor-management`, `global-payroll`, `peo`,
  `visa-immigration`, `benefits-administration`, `background-checks`, `equipment`, `relocation`, `hris`, `compliance`.
- **Prices** (one row per service + country + plan): `service` (`Eor`, `ContractorOfRecord`, `ContractorManagement`,
  `GlobalPayroll`, `Peo`), `plan`, `countryCode` (empty = global "from"), `status` (`Published`, `QuoteOnly`,
  `NotDisclosed`), `amountMinor` + `currency` (59900 = 599.00), `amountUsdMinor`, `period` (`PerEmployeeMonth`,
  `PerContractorMonth`, `PercentOfPayout`), `billing` (`Unknown`, `Monthly`, `Annual`), `isStartingPrice`, `asStated`
  (their wording), `sourceUrl`, `verifiedOn`. Prices do not change `basePriceUsd`; set it in the core fields.
- **Countries**: code + `coverage` (`OwnedEntity`, `Partner`, `Unknown`), `legalEntityName`, `sourceUrl`, `verifiedOn`.
- **Terms**: `kind` (`Deposit`, `SetupFee`, `OffboardingFee`, `FxMarkup`, `MinimumTerm`, `NoticePeriod`,
  `MinimumHeadcount`, `EarlyExitCharge`, `TransferToOwnEntity`, `VisaSponsorship`, `LabourLeasingLicence`,
  `OnboardingTime`) + `status` (`NotPublished`, `Charged`, `None`, `Offered`, `NotOffered`), `text` as stated,
  `sourceUrl`, `verifiedOn`.
- **Ratings**: `platform` (`G2`, `Trustpilot`, `Capterra`), `score`, `scale` (default 5), `reviewCount`, `sourceUrl`
  (their page on the platform), `verifiedOn`.
- **Aliases**: other names the provider is known by (former names, brands). Aliases are merge keys: never add generic
  words ("global", "eor", "payroll", "usa").

### Description

2–4 short, neutral paragraphs, plain text (no HTML, Markdown or links), a blank line between paragraphs, at most
2,000 characters, written from the provider's own site: what the company does, for whom, where it operates and how
(own entities or partners), founded/HQ if published. No marketing claims ("leading", "best", "seamless"), no prices or
numbers that will go stale. It replaces the one-sentence summary under the name on the provider page.

## Flows

1. **Create minimal**: `admin_list_providers` (search name) to rule out a duplicate, then `admin_create_provider` with
   `name`, `slug`, `website`.
2. **Research a new provider**: create it (flow 1) unless it exists, then read its own website: pricing, countries /
   coverage, services, terms / FAQ / legal pages, about page, review-platform pages. Collect everything with source
   URLs, then write it: core fields (incl. description), services, prices, countries, terms, ratings, aliases.
3. **Update an existing provider**: read our data (admin get/list tools, or the public page/API), read the provider's
   site, show the user a diff (update / add / remove, each with its source page), **wait for the user to accept**, then
   apply only the accepted changes, one tool call per resource.
4. **Scheduled rechecks** (Claude scheduled tasks; all providers or a given list): one provider at a time, fetch our
   data, fetch their site, update through the admin MCP. Unattended rules: apply only changes backed by a source page
   you fetched in this run; never delete providers; don't delete a fact just because a page failed
   to load; keep the stored `sortOrder`; end with a summary per provider (changed, added, removed, skipped and why).
