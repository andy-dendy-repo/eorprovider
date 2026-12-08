# Sources: what each site offers and how the importer reads it

Checked 2026-12-08 with the importer's user agent (`eorprovider-import/1.0`). Adapter keys are the `Source.key`
values in the database: never rename one.

## Imported

| Key | Site | Entries | Way in | Data taken |
|---|---|---|---|---|
| besteor | besteor.co | | `/data/eor-providers.json` + `/data/eor-fees-by-country.json` (CC BY 4.0) | price (own USD figure), fees/terms, countries, owned entities |
| eorselect | eorselect.com | 146 | `/data/providers.csv` + profile `.md` mirror | website, HQ, founded, services, every plan |
| eorcompass | eorcompass.com | | `/eor/eor-pricing-index.csv` (also MCP at `/mcp`) | EOR + contractor price, coverage |
| eoroverview | eoroverview.com | | `/sitemap-markdown.xml` → `/providers/*.md` | website, HQ, countries, pricing table |
| eordirectory | employerofrecord.directory | 2,704 | `/eor-sitemap.xml` → `/provider/*` (slow, 30–60 s a page) | name, website, founded |
| employerrecords | employerrecords.com | | WordPress `/wp-json/wp/v2/products` + page JSON-LD | name, website |
| eorreviewhub, eorlens, eorprices, employer-of-record-io, contractor-of-record | | | sitemap or listing page → JSON-LD | name, website |
| compareor | compareor.com | 177 | `/sitemap-reviews.xml` → `/providers/<slug>`; `Review.itemReviewed` JSON-LD; `/llms.txt` marks "EOR price on quote" | name, website, EOR price from `UnitPriceSpecification` "per employee per month" (73 published, rest quote-only) |
| employborderless | employborderless.com | 26 | `/sitemap.xml` → `/review/<slug>/` (skip `-vs-`, `best-`, `-alternatives`, `cheapest-`, `affordable-`); prices from `/eor/cost.md` | name, website, starting EOR price with check date |
| employsome | employsome.com | 171 | `/providers-sitemap.xml` → `/review/<slug>/`; name from BreadcrumbList; "Visit Website" is a same-site 301 (`/<slug>`) read without following it | name, website, services from the page title (EOR/PEO/payroll). Many local EORs. Its "From $X /month" has no unit: not imported |
| capterra | capterra.com | 49 | `/eor-employer-of-record-software/` + `?page=2` (ItemList JSON-LD) → `/p/<id>/<name>/` | name, Capterra `AggregateRating` (platform Capterra). No vendor website: Capterra's outbound links go through a redirector robots.txt disallows. "Deel Hire" next to "Deel" is skipped so it can't overwrite Deel's rating |

Site quirks:
- eorreviewhub.com drops browser-like user agents over HTTP/2; urllib's plain agent over HTTP/1.1 works.
- employsome.com answers `HEAD /<slug>` with a redirect back to the review; use GET without following redirects.
- Directory "Visit website" links often go through affiliate trackers (`partnerlinks.io`, `sjv.io`, …: see
  `GENERIC_HOSTS`) or campaign subdomains (`try.`, `get.`, `book.`: `MARKETING_SUBDOMAINS`). The importer drops the
  first and maps the second to the vendor's main domain.
- eorprovider.com (Cloudflare) answers 403 to urllib's default user agent: send `USER_AGENT` when reading the API.

## Checked and not imported

| Site | Why |
|---|---|
| eorhq.com | Down (503 maintenance page, "back in early 2027"). Recheck in 2027 |
| g2.com (`/categories/employer-of-record-eor`) | 403 to non-browser agents. Would give G2 ratings for ~80 products |
| clutch.co (`/hr/employer-of-record`) | 403 (Cloudflare challenge) |
| sourceforge.net (`/software/employer-of-record/`, 3 pages, ~88) | Mixes in HR software (BambooHR, TriNet), no vendor website, prices with no unit |
| whichpayroll.com | ~20 reviews of large providers that are already imported; no new providers |
| employerofrecord.services | 10 providers on country pages, no profiles |
| selectsoftwarereviews.com | Buyer guides only (no per-provider pages for EOR); `/tool-reviews/` disallowed |
| remotepeople.com, gloroots.com, mercans.com, payoneer.com | Vendors' own "best EOR" articles: not neutral, no structured data |
| getapp.com | EOR category returns 404 |
