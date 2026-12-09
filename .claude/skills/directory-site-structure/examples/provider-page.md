# Provider page section order

## Good

```text
Home > Deel                                   (breadcrumb, BreadcrumbList)
H1 Deel
Lead: Deel is an Employer of Record provider headquartered in the US. EOR starts at $599 per
      employee per month (published, checked 1 Dec 2026) and covers 150 countries.
H2 At a glance              <dl> website, HQ, founded, entity model, countries, owned entities, services, from price
H2 Pricing                  <table> service | countries (grouped) | price | billing
H2 Countries                owned entity vs partner counts; full list in <details>
H2 Fees and terms           deposit, FX margin, minimum term, notice, setup, offboarding (each dated)
H2 Ratings                  platform | score | reviews | checked
H2 Questions about Deel     H3 "How much does Deel cost?" ... only answerable ones
H2 Alternatives to Deel     5 links by closest price and coverage
"Data checked 1 Dec 2026"   one dated line; source URLs stay in the DB and JSON API
```

Why: facts first, each section opens with its answer, opinions replaced by dated data, every figure traceable through the JSON API.

## Bad

```text
H1 Deel Review: Is It The Best EOR In 2026?!
Hero image + "Get a quote" button
H2 Our verdict: 9.2/10      <- our opinion, not data; breaks neutrality
H2 What is an EOR?          <- generic text repeated on every provider page (duplicate content)
H2 Pricing                  "Contact sales for pricing."  <- no number, no source, no date
H2 FAQ                      questions we cannot answer from data, answered with marketing copy
(no checked dates, nothing traceable)
```
