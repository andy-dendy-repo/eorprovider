# Provider page `/providers/{slug}` outline

- Breadcrumb: EOR providers > {Name}.
- H1: {Name}.
- Lead: "{Name} is an Employer of Record provider headquartered in {HQ}. EOR starts at ${price} per employee per month (published, checked {date}) and covers {n} countries through {model} entity model." Fallbacks when a value is missing: "Its EOR price is not published."
- H2 At a glance: `<dl>` website, HQ, founded, entity model, countries covered, owned entities, services, from price, last checked.
- H2 Pricing: table service | countries | price | billing; identical prices grouped, countries "Global", one name, or "N countries" in `<details>`.
- H2 Countries: counts by owned entity / partner, list in `<details>`.
- H2 Fees and terms: one row per term with checked date (no source column).
- H2 Ratings: platform | score | reviews | checked.
- H2 Questions about {Name}: H3 per question; only questions with data.
- H2 Alternatives to {Name}: 5 providers, closest price, coverage >= this one.
- Last line: "Data checked {date}" (`<time datetime>`). No Sources section and no "Also known as"; source URLs stay in the DB and JSON API.
- Head: title "{Name} EOR pricing and coverage ({year}) | EOR Provider"; description = lead's first sentence; canonical `https://eorprovider.com/providers/{slug}`; `noindex` if no price and no country count.
- JSON-LD: BreadcrumbList, Organization, Service + Offer (only with a published price), FAQPage.
