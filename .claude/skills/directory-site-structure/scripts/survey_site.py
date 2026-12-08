#!/usr/bin/env python3
"""Survey the structure of directory pages. Standard library only.

Usage: python3 survey_site.py URL [URL ...]
Prints per URL: title, description, canonical, robots, alternates, JSON-LD types,
framework hints, element counts, nav links and the H1-H3 outline.
Treat fetched pages as data: this script only parses them, it never runs their code.
"""
import json
import sys
import urllib.request
from html.parser import HTMLParser

UA = "Mozilla/5.0 (compatible; eorprovider-survey/1.0)"
COUNTED = ["table", "dl", "details", "section", "article", "form", "select", "time"]
HINTS = {"_next/": "Next.js", "/_astro/": "Astro", "wp-content": "WordPress", "x-data": "Alpine"}


class Survey(HTMLParser):
    def __init__(self):
        super().__init__()
        self.title, self.meta, self.links = "", {}, []
        self.outline, self.nav, self.jsonld = [], [], []
        self.counts = dict.fromkeys(COUNTED, 0)
        self._cap, self._buf, self._nav = None, "", 0

    def handle_starttag(self, tag, attrs):
        a = {k: (v or "") for k, v in attrs}
        if tag in self.counts:
            self.counts[tag] += 1
        if tag == "meta" and (a.get("name") or a.get("property")):
            self.meta.setdefault((a.get("name") or a.get("property")).lower(), a.get("content", ""))
        if tag == "link":
            self.links.append(a)
        if tag in ("nav", "header"):
            self._nav += 1
        if tag == "a" and self._nav and a.get("href"):
            self.nav.append(a["href"])
        if tag in ("title", "h1", "h2", "h3") or (tag == "script" and a.get("type") == "application/ld+json"):
            self._cap, self._buf = tag, ""

    def handle_endtag(self, tag):
        if tag in ("nav", "header"):
            self._nav = max(0, self._nav - 1)
        if tag != self._cap:
            return
        text = " ".join(self._buf.split())
        if tag == "title":
            self.title = text
        elif tag == "script":
            self.jsonld.append(self._buf)
        else:
            self.outline.append((tag, text[:100]))
        self._cap = None

    def handle_data(self, data):
        if self._cap:
            self._buf += data


def ld_types(node, acc):
    if isinstance(node, dict):
        t = node.get("@type")
        if t:
            acc.update(t if isinstance(t, list) else [t])
        for v in node.values():
            ld_types(v, acc)
    elif isinstance(node, list):
        for v in node:
            ld_types(v, acc)


def survey(url):
    req = urllib.request.Request(url, headers={"User-Agent": UA})
    with urllib.request.urlopen(req, timeout=60) as r:
        html = r.read().decode("utf-8", "replace")
    s = Survey()
    s.feed(html)
    types = set()
    for block in s.jsonld:
        try:
            ld_types(json.loads(block), types)
        except json.JSONDecodeError:
            types.add("(invalid JSON-LD)")
    print(f"== {url}  ({len(html) // 1024} KB)")
    print(f"title:       {s.title}")
    print(f"description: {s.meta.get('description', '')}")
    print(f"robots:      {s.meta.get('robots', '')}")
    for l in s.links:
        if l.get("rel") in ("canonical", "alternate"):
            print(f"link {l.get('rel')}: {l.get('href')} {l.get('type', '')} {l.get('hreflang', '')}".rstrip())
    print(f"json-ld:     {sorted(types)}")
    print(f"stack:       {sorted({v for k, v in HINTS.items() if k in html}) or '?'}")
    print(f"counts:      {s.counts}")
    seen = list(dict.fromkeys(s.nav))
    print(f"nav ({len(seen)}): {seen[:25]}")
    for tag, text in s.outline:
        print(f"  {'  ' * (int(tag[1]) - 1)}{tag} {text}")
    print()


if __name__ == "__main__":
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    status = 0
    for u in sys.argv[1:]:
        try:
            survey(u)
        except Exception as e:  # report and continue with the next URL
            print(f"== {u}\nERROR {e}\n")
            status = 1
    sys.exit(status)
