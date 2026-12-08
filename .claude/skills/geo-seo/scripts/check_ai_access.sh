#!/usr/bin/env bash
# Check that AI search and training crawlers can reach a site.
# Usage: check_ai_access.sh https://eorprovider.com [path]
# Prints robots.txt rules (comments stripped), then the HTTP status each bot user agent gets.
# A 403 or a challenge page for a bot usually means Cloudflare AI Crawl Control or bot fight mode blocks it.
set -euo pipefail
site="${1:?usage: $0 https://site [path]}"
path="${2:-/}"

echo "== robots.txt (non-comment lines)"
curl -s -m 20 "$site/robots.txt" | grep -v '^\s*#' | sed '/^\s*$/d' || echo "(none)"

echo "== status per user agent for $site$path"
while IFS='|' read -r name ua; do
  code=$(curl -s -o /dev/null -m 20 -A "$ua" -w '%{http_code}' "$site$path" || echo ERR)
  printf '%-18s %s\n' "$name" "$code"
done <<'EOF'
browser|Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Safari/537.36
OAI-SearchBot|Mozilla/5.0 AppleWebKit/537.36 (KHTML, like Gecko); compatible; OAI-SearchBot/1.0; +https://openai.com/searchbot
GPTBot|Mozilla/5.0 AppleWebKit/537.36 (KHTML, like Gecko); compatible; GPTBot/1.1; +https://openai.com/gptbot
ChatGPT-User|Mozilla/5.0 AppleWebKit/537.36 (KHTML, like Gecko); compatible; ChatGPT-User/1.0; +https://openai.com/bot
ClaudeBot|Mozilla/5.0 AppleWebKit/537.36 (KHTML, like Gecko; compatible; ClaudeBot/1.0; +claudebot@anthropic.com)
Claude-SearchBot|Mozilla/5.0 (compatible; Claude-SearchBot/1.0; +https://www.anthropic.com)
Claude-User|Mozilla/5.0 (compatible; Claude-User/1.0; +Claude-User@anthropic.com)
PerplexityBot|Mozilla/5.0 AppleWebKit/537.36 (KHTML, like Gecko; compatible; PerplexityBot/1.0; +https://perplexity.ai/perplexitybot)
Googlebot|Mozilla/5.0 (compatible; Googlebot/2.1; +http://www.google.com/bot.html)
Bingbot|Mozilla/5.0 (compatible; bingbot/2.0; +http://www.bing.com/bingbot.htm)
EOF
echo "Note: spoofed user agents only test UA-based rules; Cloudflare verifies real bots by IP, so also check its AI Crawl Control dashboard."
