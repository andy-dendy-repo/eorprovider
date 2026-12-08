# robots.txt

## Good (`assets/robots.txt`)

Allows everything, names AI search and training bots so intent is explicit, states content signals and points to the sitemap.

## Bad

```text
User-agent: *
Disallow: /

User-agent: GPTBot
Disallow: /
```

Blocks the whole site and ChatGPT training. Blocking `GPTBot` does not remove us from ChatGPT search (that is `OAI-SearchBot`), but the goal of this site is to be known to every model, so we allow both.

```text
User-agent: *
Disallow: /*?
```

Blocks every filtered listing URL. Crawlers then cannot see the `noindex` on those pages and may still index the bare URL from links. Use `noindex, follow` in the page instead.

## Cloudflare

Cloudflare's managed robots.txt can prepend its own rules or content signals, and AI Crawl Control can block bots before they reach our robots.txt. After deploying, run `scripts/check_ai_access.sh https://eorprovider.com` and read the live file.
