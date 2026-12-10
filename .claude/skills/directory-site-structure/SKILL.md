---
name: directory-site-structure
description: Page types, URL patterns and section order for the eorprovider.com directory, distilled from 12 competitor EOR directories. Use when adding a page type (listing, provider, country, compare, alternatives, methodology), choosing a URL, ordering sections on a page, or re-surveying competitor sites.
---

# Directory site structure

eorprovider.com is a neutral EOR comparison directory. Competitors that AI assistants cite share one structure: a listing, one data sheet per provider, country pages, comparisons, and trust pages, all densely interlinked. Survey details: `reference.md`. SEO and JSON-LD rules for each page: the `geo-seo` skill.

## Page types (build in this order)

| # | Page type | URL | Purpose | Status |
| --- | --- | --- | --- | --- |
| 1 | Listing | `/` | Every provider in one filterable table (order set by editors, no public sort) | planned |
| 2 | Provider data sheet | `/providers/{slug}` | All sourced facts about one provider | planned |
| 3 | About + contact | `/about` | Who runs it, neutrality, listing inquiries email | planned |
| 4 | Methodology | `/methodology` | Sources, check frequency, conflict rules | next |
| 5 | Country | `/countries/{country-slug}` | "EOR in Germany": providers covering a country, owned entity first, local cost facts | later |
| 6 | Comparison | `/compare/{a}-vs-{b}` | Two providers side by side; only pairs people search | later |
| 7 | Alternatives | `/providers/{slug}/alternatives` | Providers with closest price and coverage | later |
| 8 | Best-of | `/best/{use-case}` | Ranked from data only (cheapest published price, most owned entities) | later |
| 9 | Open data | `/data/providers.csv`, `.json` | Citable dataset | next |

Every page type needs: one Razor page in its own slice under `Features/`, a sitemap entry, a line in `llms.txt`, and links in from at least two other page types.

## URL rules

- Lowercase, hyphenated, no trailing slash, no file extension except data and `.md` copies.
- Provider slug = `^[a-z0-9]+(-[a-z0-9]+)*$`, stable forever; a rename keeps the slug or adds a 301.
- Providers live under `/providers/{slug}` (decided 2026-12-08), like every competitor; the prefix leaves the root free for new page types with no slug collisions. `/providers` itself redirects (301) to `/`.
- Filters are query strings on the same URL (`/?country=de&hasPrice=true`); there is no public sort, never new paths.
- Country slugs are English names (`united-kingdom`), not ISO codes, matching how people search.

## Section order

Use `assets/listing-page-outline.md` and `assets/provider-page-outline.md`. The common order across competitors is:

1. Breadcrumb, H1, answer-first lead (number + date).
2. At-a-glance facts (`<dl>`) or the main table.
3. Detail sections, each opening with its answer: pricing, coverage, terms, ratings.
4. Question-heading FAQ built only from data we have.
5. Related links: alternatives, comparisons, countries.
6. A single "Data checked {date}" line (source URLs stay in the data and JSON API, not page links).

## Neutrality

- No paid placement, no affiliate links, no "our verdict" scores. Rankings only by a stated data field.
- Missing data is shown as "Not published", never hidden or estimated.
- Directory sources are listed after vendor sources, with `rel="nofollow"`.

## Re-survey competitors

```bash
python3 .claude/skills/directory-site-structure/scripts/survey_site.py https://besteor.co/providers/deel https://eorselect.com/providers/deel/
```

Prints title, meta, canonical, JSON-LD types, nav links and the H1-H3 outline of each URL. Update `reference.md` when a pattern changes. Do not re-probe APIs or MCP servers here; the import skill owns data sources.

## Examples

`examples/provider-page.md` (good and bad section order), `examples/urls.md` (good and bad URLs).
