# Head tags

## Good (provider page, rendered by `_Layout.cshtml` from `PageMeta`)

```html
<html lang="en">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <title>Deel EOR pricing and coverage (2026) | EOR Provider</title>
  <meta name="description" content="Deel EOR starts at $599 per employee per month (published, checked 1 Dec 2026) and covers 150 countries through a hybrid entity model.">
  <link rel="canonical" href="https://eorprovider.com/providers/deel">
  <meta name="robots" content="index, follow, max-snippet:-1, max-image-preview:large">
  <meta property="og:type" content="website">
  <meta property="og:site_name" content="EOR Provider">
  <meta property="og:title" content="Deel EOR pricing and coverage (2026)">
  <meta property="og:description" content="Deel EOR starts at $599 per employee per month ...">
  <meta property="og:url" content="https://eorprovider.com/providers/deel">
  <meta name="twitter:card" content="summary">
  <link rel="stylesheet" href="/lib/bootstrap/5.3.9/bootstrap.min.css">
  <link rel="stylesheet" href="/css/site.css?v=abc123">
  <script type="application/ld+json">{ ... }</script>
</head>
```

Why: one title with the subject and the key fact, description = the answer sentence, absolute canonical without query string, self-hosted CSS.

## Bad

```html
<html>
<head>
  <title>Deel | EOR | Best EOR | Cheap EOR | Employer of Record | EOR Provider</title>
  <meta name="description" content="Welcome to our page about Deel! Read on to learn more.">
  <link rel="canonical" href="/deel?country=de">
  <link rel="stylesheet" href="https://cdn.jsdelivr.net/npm/bootstrap@5.3.9/dist/css/bootstrap.min.css">
  <link href="https://fonts.googleapis.com/css2?family=Inter" rel="stylesheet">
</head>
```

Why bad: no `lang`, keyword-stuffed title, description with no fact, relative canonical with a query string, CDN and web-font requests (slower, third-party, against project rules).

## Filtered listing

`/?country=DE&hasPrice=true` keeps `<link rel="canonical" href="https://eorprovider.com/">` and adds `<meta name="robots" content="noindex, follow">`, so endless filter combinations never compete with `/`.
