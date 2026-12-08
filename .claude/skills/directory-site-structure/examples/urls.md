# URLs

| Good | Bad | Why |
| --- | --- | --- |
| `/deel` | `/Deel`, `/deel/`, `/provider?id=12` | lowercase, one form, readable, stable |
| `/remote-com` | `/remote` (if `remote` is reserved later) | check `ReservedSlugs` before import |
| `/?country=de&sort=-price` | `/germany/cheapest` | filters are query strings with `noindex`; paths are for indexable pages |
| `/countries/germany` | `/countries/DE`, `/eor-in-germany-2026` | English name people search; no year in URL (pages are updated, URLs stay) |
| `/compare/deel-vs-remote` | `/compare/remote-vs-deel` as a second page | one canonical order (alphabetical); 301 the other |
| `/data/providers.csv` | `/api/export?format=csv` | stable, citable file URL |
