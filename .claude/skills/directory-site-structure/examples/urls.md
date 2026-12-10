# URLs

| Good | Bad | Why |
| --- | --- | --- |
| `/providers/deel` | `/providers/Deel`, `/providers/deel/`, `/provider?id=12`, `/deel` | lowercase, one form, readable, stable, prefixed |
| `/?country=de&hasPrice=true` | `/germany/cheapest` | filters are query strings with `noindex`; paths are for indexable pages |
| `/countries/germany` | `/countries/DE`, `/eor-in-germany-2026` | English name people search; no year in URL (pages are updated, URLs stay) |
| `/compare/deel-vs-remote` | `/compare/remote-vs-deel` as a second page | one canonical order (alphabetical); 301 the other |
| `/data/providers.csv` | `/api/export?format=csv` | stable, citable file URL |
