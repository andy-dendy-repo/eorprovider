---
name: geo-seo
description: SEO and AI-search (GEO) rules for every public page of eorprovider.com - head tags, answer-first copy, JSON-LD, robots.txt, sitemap, llms.txt and AI crawler access. Use when creating or changing a Razor page, its layout, or the SEO endpoints, and when auditing the live site.
---

# SEO and AI-search visibility (GEO)

Goal: ChatGPT, Perplexity, Claude and Google AI Overviews can fetch every page, understand it from plain HTML, and quote a sentence with a number, a date and our URL.

There is no special markup that AI search requires. What gets a page cited is the same as classic SEO plus extractable facts. Evidence and links: `reference.md`.

## Checklist for every public page

1. **Server-rendered text.** All facts are in the first HTML response. No figure appears only after JavaScript runs. Filters are GET forms that work without JS.
2. **Head** (set through the layout's `PageMeta`, never per page by hand):
   - `<html lang="en">`, one `<title>` 50-65 chars: `{Subject} {what}: {key fact} | EOR Provider`.
   - `<meta name="description">` 120-160 chars = the page's answer sentence.
   - `<link rel="canonical">` absolute https URL, no query string.
   - `robots`: `index, follow, max-snippet:-1, max-image-preview:large`; any filtered, sorted or paged view: `noindex, follow`.
   - Open Graph `og:title`, `og:description`, `og:url`, `og:type`, `og:site_name`; `twitter:card`.
   - `<link rel="alternate" type="text/markdown">` once a Markdown copy exists.
3. **Answer first.** One H1. The first paragraph answers the page's main question with numbers, units and a check date: "Deel EOR starts at $599 per employee per month (published, checked 1 Dec 2026) and covers 150 countries." No marketing intro.
4. **Every figure dated; provenance in the data.** Show the "as stated" text and dates (`<time datetime>`) on the page, with a single "Data checked {date}" line at the end. Source URLs live in the DB and the JSON API, not as links in page HTML (no Source columns, no Sources section). Missing data says "Not published", never a guess or a blank cell.
5. **Structure that parses.** Real `<table>` with `<th scope>` and `<caption>` for comparisons, `<dl>` for key facts, question-shaped `<h2>`/`<h3>` for FAQs, `<details>` only for long lists (content still in the HTML).
6. **JSON-LD matches the visible text.** Only types and values the page shows. Templates in `assets/jsonld/`. Serialize with `System.Text.Json` (escapes `<`), one `<script type="application/ld+json">` per graph.
7. **Internal links.** Every provider page links to the listing, alternatives and (later) its country and comparison pages; descriptive anchor text, not "click here".
8. **Neutral, consistent facts.** The same number reads the same on the listing, the provider page, the API, llms.txt and the sitemap date. One query feeds them all.
9. **Fast.** No CDN, no web fonts, CSS-only framework, output cache, compressed responses. Target: HTML under 100 KB gzipped, LCP under 1.5 s.
10. **Thin pages are `noindex`.** A provider page with no price and no country count stays out of the index until it has data.

## Site-wide files

| File | Rule | Template |
| --- | --- | --- |
| `/robots.txt` | Allow all; name the AI search and training bots explicitly; `Content-Signal: search=yes, ai-input=yes, ai-train=yes`; `Sitemap:` line. Disallow only `/swagger/` (the read API stays crawlable). | `assets/robots.txt` |
| `/sitemap.xml` | Every indexable URL, `lastmod` = real data change date (never "now"). | `assets/sitemap.xml` |
| `/llms.txt` | H1 site name, `>` summary with headline numbers, citation note, one link line per key page. Cheap to ship; AI bots rarely read it, so it is not a priority. | `assets/llms.txt` |

## Check before every PR that touches pages

```bash
python3 .claude/skills/geo-seo/scripts/seo_audit.py http://localhost:5080/ http://localhost:5080/deel
bash .claude/skills/geo-seo/scripts/check_ai_access.sh https://eorprovider.com
```

`seo_audit.py` exits non-zero on errors (missing canonical, two H1s, invalid JSON-LD, description length). Fix errors; warnings need a reason in the PR.

## Do not

- Do not add FAQ, Review or rating markup the page does not show, or self-serving ratings of providers.
- Do not keyword-stuff titles or hide text for bots. Do not serve different content to AI user agents.
- Do not block GPTBot, ClaudeBot, PerplexityBot, OAI-SearchBot, Claude-SearchBot or Google-Extended; visibility in AI answers is the product.
- Do not load anything from a CDN or third-party analytics without the user's OK.

## Examples

Good and bad versions in `examples/`: `head.md`, `answer-first.md`, `jsonld.md`, `robots.md`.
