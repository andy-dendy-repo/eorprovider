#!/usr/bin/env python3
"""Audit pages against the geo-seo checklist. Standard library only.

Usage: python3 seo_audit.py URL [URL ...]
Exit code 1 if any page has an ERROR. Warnings are printed but do not fail.
"""
import json
import re
import sys
import urllib.request
from html.parser import HTMLParser

UA = "Mozilla/5.0 (compatible; eorprovider-seo-audit/1.0)"


class Page(HTMLParser):
    def __init__(self):
        super().__init__()
        self.lang = None
        self.title = ""
        self.meta = {}
        self.links = []
        self.h1 = []
        self.jsonld = []
        self.text = []
        self.tables = 0
        self.th_scope = 0
        self.th = 0
        self._in = None
        self._buf = ""

    def handle_starttag(self, tag, attrs):
        a = {k: (v or "") for k, v in attrs}
        if tag == "html":
            self.lang = a.get("lang")
        elif tag == "meta":
            key = a.get("name") or a.get("property")
            if key:
                self.meta.setdefault(key.lower(), a.get("content", ""))
        elif tag == "link":
            self.links.append(a)
        elif tag == "table":
            self.tables += 1
        elif tag == "th":
            self.th += 1
            self.th_scope += "scope" in a
        if tag in ("title", "h1") or (tag == "script" and a.get("type") == "application/ld+json"):
            self._in, self._buf = tag, ""

    def handle_endtag(self, tag):
        if tag != self._in:
            return
        if tag == "title":
            self.title = " ".join(self._buf.split())
        elif tag == "h1":
            self.h1.append(" ".join(self._buf.split()))
        elif tag == "script":
            self.jsonld.append(self._buf)
        self._in = None

    def handle_data(self, data):
        if self._in:
            self._buf += data
        else:
            self.text.append(data)


def types(node, acc):
    if isinstance(node, dict):
        t = node.get("@type")
        if t:
            acc.update(t if isinstance(t, list) else [t])
        for v in node.values():
            types(v, acc)
    elif isinstance(node, list):
        for v in node:
            types(v, acc)


def names(node, acc):
    if isinstance(node, dict):
        if isinstance(node.get("name"), str):
            acc.append(node["name"])
        for v in node.values():
            names(v, acc)
    elif isinstance(node, list):
        for v in node:
            names(v, acc)


def audit(url):
    errors, warns, info = [], [], []
    req = urllib.request.Request(url, headers={"User-Agent": UA})
    with urllib.request.urlopen(req, timeout=30) as r:
        status, headers, body = r.status, r.headers, r.read()
    html = body.decode("utf-8", "replace")
    p = Page()
    p.feed(html)
    text = " ".join(" ".join(p.text).split())

    info.append(f"status {status}, {len(body) // 1024} KB, content-type {headers.get('Content-Type')}")
    if headers.get("X-Robots-Tag"):
        info.append(f"X-Robots-Tag: {headers['X-Robots-Tag']}")

    if not p.lang:
        errors.append("<html> has no lang")
    if not p.title:
        errors.append("no <title>")
    elif not 30 <= len(p.title) <= 65:
        warns.append(f"title is {len(p.title)} chars (aim 50-65): {p.title!r}")
    desc = p.meta.get("description", "")
    if not desc:
        errors.append("no meta description")
    elif not 110 <= len(desc) <= 165:
        warns.append(f"description is {len(desc)} chars (aim 120-160)")
    elif not re.search(r"\d", desc):
        warns.append("description has no number; lead with the key fact")

    canon = [l.get("href", "") for l in p.links if l.get("rel", "").lower() == "canonical"]
    robots = p.meta.get("robots", "")
    if len(canon) != 1:
        errors.append(f"{len(canon)} canonical links (need exactly 1)")
    elif not canon[0].startswith("https://"):
        errors.append(f"canonical not absolute https: {canon[0]}")
    elif "?" in canon[0]:
        errors.append(f"canonical has a query string: {canon[0]}")
    if "?" in url and "noindex" not in robots:
        warns.append("URL has a query string but robots meta is not noindex")
    info.append(f"robots: {robots or '(none)'}; canonical: {canon[0] if canon else '-'}")

    if len(p.h1) != 1:
        errors.append(f"{len(p.h1)} <h1> elements (need exactly 1): {p.h1}")
    for k in ("og:title", "og:description", "og:url"):
        if k not in p.meta:
            warns.append(f"missing {k}")

    found, ld_names = set(), []
    for block in p.jsonld:
        try:
            data = json.loads(block)
        except json.JSONDecodeError as e:
            errors.append(f"invalid JSON-LD: {e}")
            continue
        types(data, found)
        names(data, ld_names)
    if not p.jsonld:
        warns.append("no JSON-LD")
    info.append(f"JSON-LD types: {sorted(found)}")
    missing = [n for n in ld_names if n not in text and n not in p.title and n not in p.h1][:5]
    if missing:
        warns.append(f"JSON-LD names not in visible text (must match page): {missing}")

    if p.tables:
        info.append(f"tables: {p.tables}, <th> with scope: {p.th_scope}/{p.th}")
    cdn = re.findall(r'(?:src|href)="(https?://(?!eorprovider\.com)[^"]+\.(?:css|js|woff2?))"', html)
    if cdn:
        errors.append(f"third-party assets (no CDN rule): {cdn[:3]}")
    if not re.search(r"\b20\d\d\b", text):
        warns.append("no year/date in visible text; figures need a checked date")
    md = [l for l in p.links if l.get("type") == "text/markdown"]
    info.append(f"markdown alternate: {md[0].get('href') if md else 'none'}")
    return errors, warns, info


def main(urls):
    failed = False
    for url in urls:
        print(f"== {url}")
        try:
            errors, warns, info = audit(url)
        except Exception as e:  # network errors are reported, not raised
            print(f"  ERROR fetch failed: {e}")
            failed = True
            continue
        for line in info:
            print(f"  info  {line}")
        for line in warns:
            print(f"  WARN  {line}")
        for line in errors:
            print(f"  ERROR {line}")
        failed |= bool(errors)
    return 1 if failed else 0


if __name__ == "__main__":
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    sys.exit(main(sys.argv[1:]))
