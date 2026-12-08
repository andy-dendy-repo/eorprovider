# GEO / SEO reference

Read when you need the evidence behind a rule in `SKILL.md`, or when a rule seems to conflict with a request. Checked 2026-12-08; re-check links that matter before relying on them.

## What the search and AI providers say

| Source | What it says | Rule it backs |
| --- | --- | --- |
| [Google: AI features and your website](https://developers.google.com/search/docs/appearance/ai-features) | AI Overviews and AI Mode need no special optimization, no AI text files and no special schema. Page must be indexable and eligible for normal Search. Keep content in text, allow crawling, use internal links, make structured data match visible text. AI traffic is counted in Search Console "Web". | 1, 5, 6, 7 |
| [Google: structured data intro](https://developers.google.com/search/docs/appearance/structured-data/intro-structured-data) | JSON-LD recommended; markup must describe visible content. | 6 |
| [OpenAI crawlers](https://developers.openai.com/api/docs/bots) | `OAI-SearchBot` = ChatGPT search results (blocking it removes you from ChatGPT search). `GPTBot` = training. `ChatGPT-User` = user-triggered fetches, robots.txt may not apply. Changes take about 24 h. | robots.txt |
| [Anthropic crawlers](https://support.claude.com/en/articles/8896518-claudebot) | `ClaudeBot` = training, `Claude-SearchBot` = search index, `Claude-User` = user-triggered. Honors robots.txt and Crawl-delay. | robots.txt |
| [Perplexity crawlers](https://docs.perplexity.ai/docs/resources/perplexity-crawlers.md) | `PerplexityBot` = index for cited answers (not training), `Perplexity-User` = user-triggered, generally ignores robots.txt. | robots.txt |
| [Bing: sitemaps in AI-powered search](https://blogs.bing.com/webmaster/July-2025/Keeping-Content-Discoverable-with-Sitemaps-in-AI-Powered-Search) | Full XML sitemap with accurate `lastmod`, plus IndexNow for changes. Bing feeds Copilot. | sitemap |
| [Cloudflare: AI traffic options (2026-07-01)](https://developers.cloudflare.com/changelog/post/2026-07-01-ai-traffic-options/) | New default from 2026-09-15 can block training and agent crawlers; managed robots.txt adds content-signal comments. Our DNS is on Cloudflare: check AI Crawl Control allows the bots. | robots.txt |
| [Content Signals](https://contentsignals.org/) | `Content-Signal: search=yes, ai-input=yes, ai-train=yes` line in robots.txt states permission for each use. | robots.txt |
| [Cloudflare: Markdown for Agents](https://developers.cloudflare.com/fundamentals/reference/markdown-for-agents) | Agents send `Accept: text/markdown`; the zone can convert HTML to Markdown at the edge. Alternative to our own `.md` routes. | Markdown copy |

## What the evidence says about tactics

- [GEO paper, Aggarwal et al., KDD 2024](https://arxiv.org/abs/2311.09735): in simulated generative engines, adding citations, quotations and statistics raised a source's visibility by up to about 40%; keyword stuffing did not help. Directional, not measured on live ChatGPT.
- llms.txt ([spec](https://llmstxt.org/)): adoption grew fast in 2026, but a log study of 137k domains found 97% of llms.txt files got zero AI-bot requests ([summary](https://ppc.land/llms-txt-adoption-rises-8-8x-but-97-of-files-get-zero-ai-requests/)). No major AI company commits to reading it. Ship it because it is cheap; do not expect traffic from it.
- FAQ rich results in Google are limited to authoritative government and health sites since 2023, so `FAQPage` markup is for machine understanding only. Keep it only where the FAQ is visible.

## What the competitor directories do (surveyed 2026-12-08)

All reachable sites are server-rendered (Next.js, Astro, WordPress) with title, description, canonical, Open Graph and JSON-LD on every page.

| Technique | Sites |
| --- | --- |
| `Product`/`SoftwareApplication` + `Offer` JSON-LD on provider pages | besteor.co, eorselect.com, eoroverview.com, employer-of-record.io, contractor-of-record.com, employerrecords.com |
| `FAQPage` + question headings on provider pages | besteor.co, eorlens.com, employer-of-record.io, contractor-of-record.com, employerrecords.com |
| `BreadcrumbList` | most provider pages |
| `Dataset` JSON-LD and open JSON/CSV data | besteor.co, eorselect.com, eorcompass.com |
| Markdown copy (`/page.md`, `rel=alternate type=text/markdown`, markdown sitemap) | eorselect.com, eoroverview.com |
| Markdown by content negotiation (`Accept: text/markdown`, `Vary: Accept`) | eorcompass.com |
| `Link` header to `llms.txt` (`rel=describedby`) and `/.well-known/api-catalog` | eorcompass.com |
| robots.txt names each AI bot; `Content-Signal` all yes | besteor.co, eorcompass.com, eorprices.com, eorreviewhub.com |
| "Cite this figure" block with a ready citation string | eorcompass.com |
| "What AI assistants say" / "AI summary" section | contractor-of-record.com, employer-of-record.io |
| Every figure with source link and "verified"/"checked" date | besteor.co, eorcompass.com, eorprices.com, eorlens.com |
| `datePublished`/`dateModified` meta | eoroverview.com |
| hreflang in 6 languages | contractor-of-record.com |
| Methodology, about, disclosure ("no paid placement"), changes log | all serious sites |

Notable copy patterns:

- besteor.co description: "Deel EOR starts at $599 per employee per month (published fee, verified Nov 2026). Covers 130 countries, with 130+ owned..." Number, unit, verification date, coverage in one sentence.
- besteor.co llms.txt "Sourcing and citation" section tells AI how to cite: "prefer linking the specific page for the figure you use".
- eorcompass.com: "Cite as: 'EOR Compass Pricing Index', updated 2026-08-18, https://eorcompass.com/".

## How to re-check

- `scripts/seo_audit.py <url>...` on our pages or a competitor page.
- `../directory-site-structure/scripts/survey_site.py <url>...` for page structure (headings, nav, JSON-LD types).
- `curl -H 'Accept: text/markdown' <url>` for content negotiation; `curl <site>/robots.txt` for bot rules.
