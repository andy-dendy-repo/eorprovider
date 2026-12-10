# Listing page `/` outline

- `<header>`: site name (link `/`), About, Methodology.
- H1: "Employer of Record (EOR) providers compared".
- Lead (generated): "{N} EOR providers compared on published price, country coverage and entity model. Median published price ${median} per employee per month. Data checked {date}."
- Filter form, `method="get"`: country (select), service (checkboxes), entity model, max price, "published price only". Submit button kept for no-JS; `filters.js` submits on change.
- Result count: "{count} providers match".
- `<table>` with `<caption>`: Provider | From (USD/employee/month) | Countries | Entity model | Services | Founded | HQ. Header cells are plain text: no public sorting; rows follow the admin-only `Provider.SortOrder` (nulls last), then name. Empty values: "Not published".
- Pagination: numbered links, 50 per page.
- H2 "Questions about EOR providers": 3-5 data-backed Q&As (cost median and range, most countries, owned entities, what an EOR is).
- `<footer>`: About, Methodology, listing inquiries email, "Data updated {date}", link to JSON API.
- JSON-LD: WebSite, Organization, ItemList (rows on this page), FAQPage.
