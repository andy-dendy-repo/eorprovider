# Competitor directory structure (surveyed 2026-12-08)

Twelve EOR directories were checked: home page, `robots.txt`, `llms.txt` and the Deel provider page. eorreviewhub.com returned 403 to a non-browser client and eorhq.com is down until early 2027. Data access (APIs, MCP, CSV) is covered by the import skill, not here.

## Site map by site

| Site | Stack | Top navigation (main page types) | Provider URL |
| --- | --- | --- | --- |
| [besteor.co](https://besteor.co/) | Next.js | providers, countries, compare, prices, best-for, blog, match (quiz), ~20 topic guides (deposits, FX fees, onboarding time, visa) | `/providers/deel` |
| [eorselect.com](https://eorselect.com/) | Next.js | providers, compare, best, countries, transparency (fee index), methodology | `/providers/deel/` |
| [eoroverview.com](https://eoroverview.com/) | Next.js | providers, compare, best, alternatives, hiring guides, glossary, awards, about | `/providers/deel/` |
| [eorcompass.com](https://eorcompass.com/) | Astro | pricing index, guides (what is an EOR, EOR cost, PEO), EOR by country | none (index + country pages) |
| [eorprices.com](https://www.eorprices.com/) | Next.js | country pages (`/employer-of-record/germany`), best, methodology, changes, disclosure | `/providers/deel` |
| [eorlens.com](https://eorlens.com/) | Vite SSR | calculator (home), hiring planner, team builder, providers, X-vs-Y, alternatives, cost by country, methodology, affiliate disclosure | `/providers/deel` |
| [employer-of-record.io](https://employer-of-record.io/) | Astro | providers, compare, countries, services (COR, AOR, payroll, PEO), best-of lists | `/providers/deel/` |
| [contractor-of-record.com](https://contractor-of-record.com/) | Astro | software, compare, alternatives, best, hire-contractors, news, glossary, editorial methodology; 6 languages | `/companies/deel/` |
| [employerrecords.com](https://employerrecords.com/) | WordPress | best list, providers (`/eor/`), compare (`/compare/a-vs-b/`), locations (`/eor-location/germany/`), cost calculator, editorial guidelines | `/eor/deel/` |
| [employerofrecord.directory](https://employerofrecord.directory/) | WordPress | search, 56 country directories (`/countries/best-eor-germany`), regions, recently added | per-firm fact sheet |
| eorreviewhub.com | n/a | 403 to scripts | `/reviews/*` |
| eorhq.com | down | | |

Takeaways:

- Page types that appear on almost every site: provider page (10/10), country page (8/10), head-to-head comparison (7/10), methodology or editorial policy (8/10), best-of lists (7/10), alternatives (5/10).
- Every site uses a path prefix for providers; none uses root-level slugs.
- Home pages lead with a task ("Where are you hiring?") or a ranked table, then country links, comparisons, FAQ.

## Provider page section order (Deel)

| Site | Sections in order (H2) |
| --- | --- |
| besteor.co | At a glance, Top alternatives, What it's built for, Full data sheet, Countries Deel names for EOR, How to sign up, Deel vs the alternatives, FAQ |
| eorselect.com | Should you pick Deel? (verdict, strengths, score), Deel by the numbers (cost, fee at 1/5/20 employees), Where Deel operates (who legally employs, how it runs, transparency), market and customer sentiment, Reddit, founder quotes, track record, changes, funding, How Deel compares |
| eoroverview.com | Verdict, About, Latest updates, Pros and cons, Awards, Offers, Benefits, Pricing, Fees and terms, Countries, Currencies, Integrations, Ratings, Ratings over time, Video, Rankings, Payroll, Comparison, Alternatives, Similar coverage, FAQ, How we review |
| eorlens.com | At a glance, Billing and tax, Cost position, Where it operates, Contractor pricing, vs alternatives, Strengths and limitations, Pricing transparency (one H3 per fee: FX, deposit, setup, offboarding, minimum headcount, minimum term, support), FAQ (9 questions), Sources |
| employer-of-record.io | Verdict (best for / not for), Services, Alternatives, Pricing, Cost at volume, Price vs others, Score, Key facts, Countries, Who it fits, Pros and cons, Reviews, AI summary, Trust and registration, More alternatives, Compare, Questions |
| contractor-of-record.com | Best for, Not ideal for, Verdict, Key facts, Payouts and documents, Coverage, Pricing, Cost at your volume, Pros, Cons, What users say, How it compares, What AI assistants say, In-depth review, FAQ, Sources |
| employerrecords.com | What is Deel (key facts), Verdict and score, Pros and cons, Features, Pricing, Coverage, Integrations, Is it right for you, Comparison, User ratings, FAQ, Recently updated |

Common core, in this order: at a glance -> pricing -> coverage -> terms/fees -> fit (best for / not for) -> alternatives/comparison -> FAQ -> sources. Opinion sections (verdict, scores, pros/cons) are common but conflict with our neutral, data-only stance; we replace them with sourced facts.

## Trust signals seen

- "Every figure links to its source and shows the date of our last check" (eorprices.com, besteor.co, eorcompass.com).
- Disclosure pages: affiliate or "no provider pays for placement".
- Named author or organization in JSON-LD (`Person`, `Organization` with address) on eoroverview.com and eorselect.com.
- Change logs (`/changes` on eorprices.com, "What changed for Deel" on eorselect.com).
