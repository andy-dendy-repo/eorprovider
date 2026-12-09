#!/usr/bin/env python3
"""Import EOR providers from directory sites into eorprovider via PUT /api/import/items.

Standard library only. One adapter per source turns that source's data into the upsert body
(UpsertSourceItemRequest). Run `--dry-run` first: it writes the bodies to a JSONL file and sends nothing.

  python3 -I import_providers.py --list
  python3 -I import_providers.py --source besteor --dry-run /tmp/besteor.jsonl
  X_IMPORT_KEY=... python3 -I import_providers.py --source all --api https://eorprovider.com

Rules the adapters follow (see SKILL.md):
  * Only facts the source states. No guessing, no prices from review pages without a stated basis.
  * Prices only from structured sources (datasets, Markdown plan tables); identity-only sources send name + website.
  * Every provider carries aliases (clean name, full name, "formerly" names, website domain) so sources merge.
"""
from __future__ import annotations

import argparse
import csv
import gzip
import hashlib
import html
import io
import json
import os
import re
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
import urllib.robotparser
from pathlib import Path

USER_AGENT = "eorprovider-import/1.0 (+https://eorprovider.com)"
CACHE_DIR = Path(os.environ.get("EOR_IMPORT_CACHE", "/tmp/eor-import-cache"))
TODAY = time.strftime("%Y-%m-%d")

# ---------------------------------------------------------------------------------------------------------------------
# HTTP
# ---------------------------------------------------------------------------------------------------------------------


ROBOTS: dict[str, urllib.robotparser.RobotFileParser] = {}


def allowed(url: str) -> bool:
    """robots.txt check for our user agent (unreachable robots.txt = allowed)."""
    parts = urllib.parse.urlsplit(url)
    origin = f"{parts.scheme}://{parts.netloc}"
    if origin not in ROBOTS:
        parser = urllib.robotparser.RobotFileParser()
        try:
            req = urllib.request.Request(origin + "/robots.txt", headers={"User-Agent": USER_AGENT})
            with urllib.request.urlopen(req, timeout=30) as resp:
                parser.parse(resp.read().decode("utf-8", errors="replace").splitlines())
        except Exception:  # noqa: BLE001
            parser.parse([])
        ROBOTS[origin] = parser
    return ROBOTS[origin].can_fetch(USER_AGENT, url)


def fetch(url: str, *, cache: bool = True, retries: int = 3, timeout: int = 60) -> str | None:
    """GET a URL as text. Cached on disk (per run folder) so re-runs and dry runs do not hammer the sites.
    URLs that robots.txt disallows for our agent are skipped."""
    if not allowed(url):
        log(f"  skip {url}: disallowed by robots.txt")
        return None
    key = CACHE_DIR / hashlib.sha256(url.encode()).hexdigest()
    if cache and key.exists():
        return key.read_text(encoding="utf-8")
    for attempt in range(retries):
        try:
            # Some sites drop browser-like or unknown agents over HTTP/2; urllib speaks HTTP/1.1 with a plain agent.
            req = urllib.request.Request(url, headers={"User-Agent": USER_AGENT, "Accept-Encoding": "gzip"})
            with urllib.request.urlopen(req, timeout=timeout) as resp:
                raw = resp.read()
                if resp.headers.get("Content-Encoding") == "gzip":
                    raw = gzip.decompress(raw)
                text = raw.decode(resp.headers.get_content_charset() or "utf-8", errors="replace")
            if cache:
                CACHE_DIR.mkdir(parents=True, exist_ok=True)
                key.write_text(text, encoding="utf-8")
            time.sleep(0.3)  # be polite
            return text
        except urllib.error.HTTPError as e:
            if e.code in (404, 410, 401, 403):
                log(f"  skip {url}: HTTP {e.code}")
                return None
            log(f"  retry {url}: HTTP {e.code}")
        except Exception as e:  # noqa: BLE001 - network errors of every kind are retried
            log(f"  retry {url}: {e}")
        time.sleep(2 * (attempt + 1))
    return None


class _NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *args, **kwargs):  # noqa: D102 - keep the 3xx so its Location can be read
        return None


def redirect_target(url: str) -> str | None:
    """Where a directory's 'Visit website' link (/go/vendor, /slug) points, without following it. Cached."""
    if not allowed(url):
        return None
    key = CACHE_DIR / ("redirect-" + hashlib.sha256(url.encode()).hexdigest())
    if key.exists():
        return key.read_text(encoding="utf-8") or None
    target = ""
    try:
        req = urllib.request.Request(url, headers={"User-Agent": USER_AGENT})  # GET: some sites answer HEAD differently
        urllib.request.build_opener(_NoRedirect).open(req, timeout=30)
    except urllib.error.HTTPError as e:
        if e.code in (301, 302, 303, 307, 308):
            target = urllib.parse.urljoin(url, e.headers.get("Location") or "")
    except Exception as e:  # noqa: BLE001
        log(f"  no redirect for {url}: {e}")
        return None
    CACHE_DIR.mkdir(parents=True, exist_ok=True)
    key.write_text(target, encoding="utf-8")
    time.sleep(0.3)
    return target or None


def sitemap_urls(url: str) -> list[str]:
    """All <loc> URLs of a sitemap, following sitemap indexes."""
    text = fetch(url) or ""
    locs = [html.unescape(u) for u in re.findall(r"<loc>\s*([^<\s]+)\s*</loc>", text)]
    if "<sitemapindex" in text:
        return [u for child in locs for u in sitemap_urls(child)]
    return locs


def log(message: str) -> None:
    print(message, file=sys.stderr, flush=True)


# ---------------------------------------------------------------------------------------------------------------------
# Normalizing helpers
# ---------------------------------------------------------------------------------------------------------------------

GENERIC_HOSTS = {
    "linkedin.com", "google.com", "facebook.com", "twitter.com", "x.com", "youtube.com", "g2.com", "capterra.com",
    "trustpilot.com", "crunchbase.com", "wikipedia.org", "github.com", "instagram.com", "medium.com",
    # affiliate trackers that directories' "Visit website" buttons point to
    "partnerlinks.io", "sjv.io", "pxf.io", "prf.hn", "awin1.com", "shareasale.com", "linksynergy.com",
    "impact.com", "tapfiliate.com", "firstpromoter.com", "rewardful.com",
}
# Campaign subdomains (try.employmenthero.com, get.papayaglobal.com) stand for the vendor's main site.
MARKETING_SUBDOMAINS = {"get", "try", "book", "join", "go", "lp", "landing", "start", "info", "offers"}
SUFFIXES = re.compile(
    r"[\s,]+(inc\.?|ltd\.?|llc|gmbh|limited|pte\.? ltd\.?|corp\.?|corporation|co\.?|s\.?a\.?|b\.?v\.?|plc)$", re.I)


def clean_name(name: str) -> str:
    """Display name: no parenthetical, no 'formerly ...', no corporate suffix, single spaces."""
    n = html.unescape(name or "").strip()
    n = re.sub(r"\s*\((?:formerly|previously|now|fka)?[^)]*\)", "", n, flags=re.I)
    n = re.sub(r"\s*[-–|,]\s*(formerly|previously)\b.*$", "", n, flags=re.I)
    # "Africa Deployments - Employer of Record & Payroll Solutions" -> "Africa Deployments"
    n = re.sub(r"\s+[-–|:]\s+.*\b(employer of record|eor|payroll|peo|hr|global|solutions?|services?)\b.*$", "", n, flags=re.I)
    n = SUFFIXES.sub("", n).strip(" -–|,&")
    return re.sub(r"\s+", " ", n)


def host_of(url: str | None) -> str | None:
    if not url:
        return None
    try:
        host = urllib.parse.urlsplit(url.strip()).hostname
    except ValueError:
        return None
    if not host:
        return None
    host = host.lower().removeprefix("www.")
    first, _, rest = host.partition(".")
    if first in MARKETING_SUBDOMAINS and "." in rest:
        host = rest
    return None if any(host == g or host.endswith("." + g) for g in GENERIC_HOSTS) else host


def website_of(url: str | None) -> str | None:
    """Root of a vendor URL: https://www.deel.com/pricing -> https://www.deel.com/."""
    if not url or not host_of(url):
        return None
    parts = urllib.parse.urlsplit(url.strip())
    if parts.scheme not in ("http", "https"):
        return None
    host = parts.hostname.lower()
    first, _, rest = host.removeprefix("www.").partition(".")
    if first in MARKETING_SUBDOMAINS and "." in rest:
        host = rest
    return f"https://{host}/"


# Words that must never be an alias: the API merges any two providers that share one.
GENERIC_ALIASES = {
    "eor", "employer of record", "global", "hr", "payroll", "peo", "cor", "usa", "us", "uk", "eu", "partners",
    "partner", "group", "inc", "ltd", "llc", "limited", "international", "services", "solutions", "consulting",
    "worldwide", "global hr", "hr solutions", "staffing", "recruitment", "the", "co", "company", "holdings",
}


def is_generic(value: str) -> bool:
    v = value.strip().lower()
    country_code("")  # loads the country-name map on first use
    return v in GENERIC_ALIASES or len(v) < 3 or "#" in v or v in COUNTRY_CODES


def aliases_for(raw_name: str, website: str | None, *extra: str) -> list[str]:
    """Match keys sent with every provider. The API matches a provider on any exact (normalized) alias,
    so a generic word (see GENERIC_ALIASES) or a country name would merge unrelated providers: never send one."""
    out: list[str] = []

    def add(value: str | None) -> None:
        if value:
            v = re.sub(r"\s+", " ", html.unescape(value)).strip()
            if len(v) <= 200 and not is_generic(v) and v.lower() not in (a.lower() for a in out):
                out.append(v)

    add(raw_name)
    add(clean_name(raw_name))
    for m in re.finditer(r"\b(?:formerly|previously|fka|now)\s+([^),]+)", raw_name or "", re.I):
        add(clean_name(m.group(1)))
    for m in re.finditer(r"\(([^)]+)\)", raw_name or ""):
        inner = m.group(1).strip()
        if len(inner) < 40 and ":" not in inner and not re.match(r"(formerly|previously|now|fka)\b", inner, re.I):
            add(inner)  # "G-P (Globalization Partners)" -> "Globalization Partners"
    base = clean_name(raw_name)
    add(re.sub(r"[^\w&]+", " ", base).strip())  # "EOR.Vietnam" -> "EOR Vietnam"
    stripped = re.sub(r"\s+(eor|employer of record)$", "", base, flags=re.I)
    if len(stripped) >= 3:
        add(stripped)  # "Rippling EOR" also matches "Rippling"
    add(host_of(website))  # the domain is the strongest cross-source key ("usemultiplier.com")
    for e in extra:
        add(e)
    return out


COUNTRY_CODES: dict[str, str] = {}
COUNTRY_EXTRA = {
    "uk": "GB", "united kingdom": "GB", "great britain": "GB", "england": "GB", "usa": "US", "us": "US",
    "united states": "US", "united states of america": "US", "uae": "AE", "united arab emirates": "AE",
    "south korea": "KR", "korea": "KR", "russia": "RU", "vietnam": "VN", "czech republic": "CZ", "czechia": "CZ",
    "hong kong": "HK", "taiwan": "TW", "the netherlands": "NL", "netherlands": "NL", "turkey": "TR", "türkiye": "TR",
    "ivory coast": "CI", "côte d'ivoire": "CI", "estonia": "EE", "israel": "IL", "cyprus": "CY", "malta": "MT",
}


def country_code(name: str | None) -> str | None:
    """Country name (or a code) -> ISO 3166-1 alpha-2, from the open datasets' own name/code pairs."""
    if not COUNTRY_CODES:
        COUNTRY_CODES.update(COUNTRY_EXTRA)
        facts = fetch("https://eorselect.com/data/country-facts.csv") or ""
        for row in read_csv(facts):
            if row.get("iso") and row.get("country"):
                COUNTRY_CODES.setdefault(row["country"].strip().lower(), row["iso"].strip().upper())
    if not name:
        return None
    n = name.strip().lower()
    if re.fullmatch(r"[a-z]{2}", n) and n.upper() in COUNTRY_CODES.values():
        return n.upper()
    # "London, United Kingdom" -> try the last comma part too
    for candidate in (n, n.split(",")[-1].strip(), n.split("(")[0].strip()):
        if candidate in COUNTRY_CODES:
            return COUNTRY_CODES[candidate]
    return None


def read_csv(text: str) -> list[dict[str, str]]:
    """CSV with leading '#' comment lines (eorselect, eorcompass)."""
    lines = [line for line in text.splitlines() if not line.startswith("#")]
    return list(csv.DictReader(io.StringIO("\n".join(lines))))


def to_int(value) -> int | None:
    try:
        return int(float(str(value).replace(",", "").replace("+", "").strip()))
    except (TypeError, ValueError):
        return None


def year(value) -> int | None:
    m = re.search(r"\b(1[89]\d\d|20\d\d)\b", str(value or ""))
    return int(m.group(1)) if m else None


CURRENCY_SIGNS = {"$": "USD", "US$": "USD", "€": "EUR", "£": "GBP", "USD": "USD", "EUR": "EUR", "GBP": "GBP"}


def parse_money(text: str) -> tuple[int, str] | None:
    """'from $459 per employee' -> (45900, 'USD'). Minor units; None if no amount or an unknown currency."""
    m = re.search(r"(US\$|\$|€|£|USD|EUR|GBP)\s?([\d,]+(?:\.\d+)?)", text or "")
    if not m:
        return None
    amount = float(m.group(2).replace(",", ""))
    return int(round(amount * 100)), CURRENCY_SIGNS[m.group(1)]


FX_PER_EUR: dict[str, float] = {}


def usd_minor(minor: int, currency: str) -> int | None:
    """Convert to US cents with the ECB daily reference rates (sorting only; the stated amount is kept as is)."""
    if currency == "USD":
        return minor
    if not FX_PER_EUR:
        xml = fetch("https://www.ecb.europa.eu/stats/eurofxref/eurofxref-daily.xml") or ""
        FX_PER_EUR.update({c: float(r) for c, r in re.findall(r"currency='([A-Z]{3})' rate='([\d.]+)'", xml)})
        FX_PER_EUR["EUR"] = 1.0
    if currency not in FX_PER_EUR or "USD" not in FX_PER_EUR:
        return None
    return int(round(minor / FX_PER_EUR[currency] * FX_PER_EUR["USD"]))


def price(service: str, text: str, *, plan=None, country=None, billing=None, source_url=None, verified=None,
          period="PerEmployeeMonth", starting=None) -> dict | None:
    money = parse_money(text)
    if not money:
        return None
    minor, currency = money
    return {
        "service": service, "plan": (plan or None) and plan[:100], "countryCode": country, "status": "Published",
        "amountMinor": minor, "currency": currency, "amountUsdMinor": usd_minor(minor, currency),
        "period": period, "billing": billing or "Unknown",
        "isStartingPrice": bool(starting if starting is not None else re.search(r"\bfrom\b|starting", text, re.I)),
        "asStated": text.strip()[:500], "sourceUrl": source_url, "verifiedOn": verified,
    }


def quote_only(service: str, *, plan=None, source_url=None, verified=None) -> dict:
    return {"service": service, "plan": plan, "status": "QuoteOnly", "period": "PerEmployeeMonth",
            "isStartingPrice": False, "sourceUrl": source_url, "verifiedOn": verified}


def dedupe(items: list[dict], key) -> list[dict]:
    seen, out = set(), []
    for item in items:
        if item and key(item) not in seen:
            seen.add(key(item))
            out.append(item)
    return out


def md_table(md: str, heading: str) -> list[list[str]]:
    """Rows (cells) of the first Markdown table under '## heading'."""
    m = re.search(rf"^##+ {re.escape(heading)}\s*$(.*?)(?=^## |\Z)", md, re.M | re.S)
    if not m:
        return []
    rows = []
    for line in m.group(1).splitlines():
        if line.startswith("|") and not re.match(r"^\|[\s:|-]+\|$", line):
            rows.append([c.strip() for c in line.strip().strip("|").split("|")])
    return rows[1:]  # drop header


def md_facts(md: str, heading: str) -> dict[str, str]:
    return {r[0].lower(): r[1] for r in md_table(md, heading) if len(r) >= 2}


def json_ld(page: str) -> list[dict]:
    """Every JSON-LD node on a page, @graph flattened."""
    nodes = []
    for block in re.findall(r"<script[^>]*application/ld\+json[^>]*>(.*?)</script>", page or "", re.S):
        try:
            data = json.loads(block.strip())
        except json.JSONDecodeError:
            continue
        stack = data if isinstance(data, list) else [data]
        for node in stack:
            if isinstance(node, dict):
                nodes.extend(node.get("@graph", [node]) if "@graph" in node else [node])
    return nodes


SERVICE_WORDS = [
    (r"employer of record|\beor\b", "Eor"), (r"contractor of record|\bcor\b", "ContractorOfRecord"),
    (r"contractor (payments|management)|contractors?$", "ContractorManagement"), (r"payroll", "GlobalPayroll"),
    (r"\bpeo\b", "Peo"), (r"visa|immigration|relocation", "VisaSponsorship"),
]
PRICE_SERVICE = {"Eor", "ContractorOfRecord", "ContractorManagement", "GlobalPayroll", "Peo"}


def services_from(text: str) -> list[str]:
    found = []
    for part in re.split(r",|/|;", text or ""):
        for pattern, service in SERVICE_WORDS:
            if re.search(pattern, part.strip(), re.I) and service not in found:
                found.append(service)
                break
    return found


PAGE_WORDS = re.compile(r"\s+(?:EOR|employer of record)?\s*(?:review|reviews|pricing|prices|profile)\b.*$", re.I)


def item(source: dict, url: str, external_id: str | None, type_: str, provider: dict) -> dict:
    provider = {k: v for k, v in provider.items() if v not in (None, [], "")}
    own = host_of(source["baseUrl"])
    if provider.get("website") and host_of(provider["website"]) == own:  # a link back to the directory itself
        provider.pop("website")
        provider["aliases"] = [a for a in provider.get("aliases", []) if a.lower() != own]
    return {"source": source, "url": url, "externalId": external_id, "type": type_, "provider": provider}


# ---------------------------------------------------------------------------------------------------------------------
# Adapters: each yields upsert bodies
# ---------------------------------------------------------------------------------------------------------------------

BESTEOR = {"key": "besteor", "name": "BestEOR.co", "baseUrl": "https://besteor.co/", "format": "JsonDataset",
           "license": "CC BY 4.0"}


def besteor(limit=None):
    """besteor.co open dataset (CC BY 4.0): providers + fees by country, every figure with its vendor source URL."""
    data = json.loads(fetch("https://besteor.co/data/eor-providers.json") or '{"providers": []}')
    fees = json.loads(fetch("https://besteor.co/data/eor-fees-by-country.json") or "{}")
    by_provider: dict[str, list] = {}
    for country in fees.get("countries", []):
        for fee in country.get("fees", []):
            by_provider.setdefault(fee["provider"], []).append((country["country_code"], fee))

    model = {"owned-entity eor": "OwnedEntities", "hybrid eor": "Hybrid", "aggregator eor": "Aggregator"}
    term_status = {"required": "Charged", "sometimes": "Charged", "charged": "Charged", "markup": "Charged",
                   "none": "None", "no-markup": "None", "not-published": "NotPublished", "offered": "Offered",
                   "partner": "Offered"}

    for p in data["providers"][:limit]:
        src = p.get("price_source_url")
        website = website_of(src) or website_of(p.get("founded_source_url"))
        prices = []
        if p.get("eor_monthly_price_usd"):
            base = price("Eor", p.get("eor_price_text") or f"${p['eor_monthly_price_usd']}", source_url=src,
                         verified=p.get("price_verified_on"), starting=True)
            if base:
                base["amountUsdMinor"] = int(round(float(p["eor_monthly_price_usd"]) * 100))  # besteor's own USD figure
            prices.append(base)
        else:
            prices.append(quote_only("Eor", source_url=src, verified=p.get("price_verified_on")))
        countries = []
        for code, fee in by_provider.get(p["provider"], []):
            countries.append({"countryCode": code, "coverage": "OwnedEntity" if fee.get("own_entity") else "Unknown",
                              "sourceUrl": fee.get("source_url"), "verifiedOn": p.get("fees_verified_on")})
            if fee.get("stated_on") == "country page" and fee.get("monthly_fee_usd"):
                prices.append(price("Eor", fee.get("fee_as_stated") or f"${fee['monthly_fee_usd']}", country=code,
                                    source_url=fee.get("source_url"), verified=p.get("price_verified_on"),
                                    starting=False))

        terms = []
        for kind, prefix, verified in [("Deposit", "deposit", "fees_verified_on"),
                                       ("SetupFee", "setup_fee", "fees_verified_on"),
                                       ("OffboardingFee", "offboarding_fee", "fees_verified_on"),
                                       ("FxMarkup", "fx", "fees_verified_on"),
                                       ("VisaSponsorship", "visa", "visa_verified_on")]:
            status = term_status.get(p.get(f"{prefix}_status") or "")
            if status:
                terms.append({"kind": kind, "status": status, "text": (p.get(f"{prefix}_terms") or None),
                              "sourceUrl": p.get(f"{prefix}_source_url") or None, "verifiedOn": p.get(verified)})
        for kind, prefix, status in [("MinimumTerm", "minimum_term", "Charged"),
                                     ("EarlyExitCharge", "exit_charge", "Charged"),
                                     ("MinimumHeadcount", "minimum_headcount", "Charged"),
                                     ("TransferToOwnEntity", "transfer_to_own_entity", "Offered")]:
            if p.get(f"{prefix}_terms"):
                terms.append({"kind": kind, "status": status, "text": p[f"{prefix}_terms"][:1000],
                              "sourceUrl": p.get(f"{prefix}_source_url") or None, "verifiedOn": p.get("fees_verified_on")})

        services = ["Eor"] + (["VisaSponsorship"] if p.get("visa_status") in ("offered", "partner") else [])
        slug = p.get("besteor_profile_slug") or re.sub(r"\W+", "-", p["provider"].lower()).strip("-")
        yield item(BESTEOR, f"https://besteor.co/providers/{slug}", slug, "DatasetRecord", {
            "name": clean_name(p["provider"]), "aliases": aliases_for(p["provider"], website), "website": website,
            "foundedYear": p.get("founded_year"), "entityModel": model.get((p.get("model") or "").lower()),
            "services": services, "prices": dedupe([x for x in prices if x], lambda x: (x["service"], x.get("countryCode"), x.get("plan"))),
            "terms": terms, "countries": dedupe(countries, lambda c: c["countryCode"]),
        })


EORSELECT = {"key": "eorselect", "name": "EOR Select", "baseUrl": "https://eorselect.com/", "format": "Markdown",
             "license": "Free to use with attribution"}
PRODUCT_SERVICE = {"employer of record": "Eor", "contractor management": "ContractorManagement",
                   "contractor of record": "ContractorOfRecord", "payroll": "GlobalPayroll", "peo": "Peo"}


NOT_A_SERVICE_PLAN = re.compile(r"\banalytics\b", re.I)


def merge_services(listed: list[str], priced: list[str]) -> list[str]:
    """Listed services, then any service a published plan is for (order kept, no duplicates)."""
    return list(dict.fromkeys([*listed, *priced]))


def eorselect(limit=None):
    """eorselect.com providers.csv (146 rows) + each profile's Markdown mirror (key facts and every published plan)."""
    rows = read_csv(fetch("https://eorselect.com/data/providers.csv") or "")
    for row in rows[:limit]:
        profile = row["profile_url"]
        md = fetch(profile.rstrip("/") + ".md") or ""
        facts = md_facts(md, "Key facts")
        website = website_of(facts.get("website"))
        verified = row.get("as_of") or None
        prices = []
        m = re.search(r"^### Every plan .*?$(.*?)(?=^#|\Z)", md, re.M | re.S)
        for line in (m.group(1).splitlines() if m else []):
            cells = [c.strip() for c in line.strip().strip("|").split("|")]
            if len(cells) < 6 or cells[0] in ("Product", "---") or cells[0].startswith("-"):
                continue
            product, plan, text, billing, src, checked = cells[:6]
            service = PRODUCT_SERVICE.get(product.lower())
            if not service or NOT_A_SERVICE_PLAN.search(plan):
                continue  # e.g. Playroll "global payroll analytics": reporting on other payrolls, not payroll itself
            if "per employee per month" in text:
                period = "PerEmployeeMonth"
            elif "per contractor per month" in text:
                period = "PerContractorMonth"
            else:
                continue  # unit not stated, one-off, percent: not comparable
            prices.append(price(service, text, plan=plan, period=period,
                                billing=billing if billing in ("Annual", "Monthly") else "Unknown",
                                source_url=src if src.startswith("http") else None,
                                verified=checked if re.fullmatch(r"\d{4}-\d\d-\d\d", checked) else verified))
        if not any(p and p["service"] == "Eor" for p in prices):
            from_price = row.get("eor_from") and price("Eor", f"from {row['eor_currency'] or 'USD'} {row['eor_from']}",
                                                       source_url=profile, verified=verified, starting=True)
            if from_price:
                prices.append(from_price)
            else:
                prices.append(quote_only("Eor", source_url=profile, verified=verified))
        yield item(EORSELECT, profile, row["slug"], "ProviderProfile", {
            "name": clean_name(row["name"]), "aliases": aliases_for(row["name"], website), "website": website,
            "foundedYear": year(facts.get("founded")), "headquartersCountry": country_code(facts.get("headquarters")),
            # A published plan for a service proves the provider offers it, even when "Key facts" leaves it out.
            "services": merge_services(services_from(facts.get("services", "")) or ["Eor"],
                                       [p["service"] for p in prices if p and p.get("status") != "QuoteOnly"]),
            "countriesCovered": to_int(row.get("coverage_countries")) or to_int(facts.get("countries covered")),
            "prices": dedupe([x for x in prices if x], lambda x: (x["service"], x.get("countryCode"), x.get("plan"))),
        })


EORCOMPASS = {"key": "eorcompass", "name": "EOR Compass", "baseUrl": "https://eorcompass.com/", "format": "Csv",
              "license": "https://eorcompass.com/terms"}


def eorcompass(limit=None):
    """eorcompass.com pricing index CSV: advertised EOR and contractor prices, verified verbatim."""
    csv_url = "https://eorcompass.com/eor/eor-pricing-index.csv"
    for row in read_csv(fetch(csv_url) or "")[:limit]:
        website, src, checked = website_of(row["source_url"]), row["source_url"], row.get("checked_on") or None
        prices = []
        if row.get("eor_price_usd_per_employee_month"):
            prices.append(price("Eor", f"${row['eor_price_usd_per_employee_month']}", source_url=src, verified=checked,
                                starting=True))
        elif row.get("pricing_status") == "not-published":
            prices.append({"service": "Eor", "status": "NotDisclosed", "isStartingPrice": False, "sourceUrl": src,
                           "verifiedOn": checked})
        if row.get("contractor_price_usd_per_month"):
            prices.append(price("ContractorManagement", f"${row['contractor_price_usd_per_month']}",
                                period="PerContractorMonth", source_url=src, verified=checked, starting=True))
        slug = re.sub(r"\W+", "-", clean_name(row["vendor"]).lower()).strip("-")
        yield item(EORCOMPASS, f"{csv_url}#{slug}", slug, "DatasetRecord", {
            "name": clean_name(row["vendor"]), "aliases": aliases_for(row["vendor"], website), "website": website,
            "services": ["Eor"], "countriesCovered": to_int(row.get("coverage_claim_countries")),
            "prices": [x for x in prices if x],
        })


EOROVERVIEW = {"key": "eoroverview", "name": "EOR Overview", "baseUrl": "https://eoroverview.com/",
               "format": "Markdown"}


def eoroverview(limit=None):
    """eoroverview.com Markdown mirrors of provider reviews (sitemap-markdown.xml)."""
    urls = [u for u in sitemap_urls("https://eoroverview.com/sitemap-markdown.xml") if re.search(r"/providers/[^/]+\.md$", u)]
    for md_url in urls[:limit]:
        md = fetch(md_url)
        if not md:
            continue
        title = re.match(r"#\s*(.+?)\s+review\b", md, re.I)
        if not title:
            continue
        raw = title.group(1)
        canonical = (re.search(r"Canonical page:\s*(\S+)", md) or [None, md_url[:-3] + "/"])[1]
        company = md_facts(md, "Company")
        website = website_of(company.get("website"))
        coverage = md_facts(md, "Country coverage")
        prices = []
        for cells in md_table(md, "Pricing"):
            if len(cells) < 2:
                continue
            service = services_from(cells[0])
            service = service[0] if service and service[0] in PRICE_SERVICE else None
            if not service:
                continue
            if re.search(r"quote|contact|custom", cells[1], re.I):
                prices.append(quote_only(service, plan=cells[0], source_url=canonical))
            elif re.search(r"per (employee|month)|/mo|flat|from", cells[1], re.I) and "%" not in cells[1]:
                prices.append(price(service, cells[1], plan=cells[0], source_url=canonical, starting=True,
                                    period="PerContractorMonth" if service in ("ContractorManagement", "ContractorOfRecord") else "PerEmployeeMonth"))
        slug = md_url.rstrip("/").rsplit("/", 1)[-1][:-3]
        yield item(EOROVERVIEW, canonical, slug, "ProviderProfile", {
            "name": clean_name(raw), "aliases": aliases_for(raw, website), "website": website,
            "foundedYear": year(company.get("founded")), "headquartersCountry": country_code(company.get("headquarters")),
            "services": ["Eor"], "countriesCovered": to_int(coverage.get("active countries")),
            "prices": dedupe([x for x in prices if x], lambda x: (x["service"], x.get("countryCode"), x.get("plan"))),
        })


DIRECTORY = {"key": "eordirectory", "name": "TheEORDirectory", "baseUrl": "https://employerofrecord.directory/",
             "format": "Html", "license": "Reuse with attribution"}


def eordirectory(limit=None):
    """employerofrecord.directory provider fact sheets: Organization JSON-LD + the 'Fact | Value' table."""
    urls = [u for u in sitemap_urls("https://employerofrecord.directory/eor-sitemap.xml") if "/provider/" in u]
    for url in urls[:limit]:
        page = fetch(url, timeout=90)
        if not page:
            continue
        org = next((n for n in json_ld(page) if n.get("@type") == "Organization"
                    and "employerofrecord.directory" not in str(n.get("url", ""))), None)
        if not org or not org.get("name"):
            continue
        facts = {}
        for k, v in re.findall(r"<tr><td>(.*?)</td><td>(.*?)</td></tr>", page, re.S):
            facts[re.sub(r"<[^>]+>", "", k).strip().lower()] = v
        href = re.search(r'href="(https?://[^"]+)"', facts.get("website", ""))
        website = website_of(href.group(1) if href else None)
        slug = url.rstrip("/").rsplit("/", 1)[-1]
        yield item(DIRECTORY, url, slug, "ProviderProfile", {
            "name": clean_name(org["name"]), "aliases": aliases_for(org["name"], website), "website": website,
            "foundedYear": year(org.get("foundingDate") or re.sub(r"<[^>]+>", "", facts.get("established", ""))),
            "services": ["Eor"],
        })


EMPLOYERRECORDS = {"key": "employerrecords", "name": "EmployerRecords", "baseUrl": "https://employerrecords.com/",
                   "format": "Html"}


def employerrecords(limit=None):
    """employerrecords.com (WordPress): the public REST API lists the 'products' (provider reviews); the page's
    SoftwareApplication JSON-LD gives the vendor URL. Identity only: the JSON-LD price has no stated basis."""
    entries, page_no = [], 1
    while True:
        batch = fetch(f"https://employerrecords.com/wp-json/wp/v2/products?per_page=100&page={page_no}&_fields=id,slug,link,title")
        rows = json.loads(batch) if batch and batch.strip().startswith("[") else []
        entries += rows
        if len(rows) < 100:
            break
        page_no += 1
    for e in entries[:limit]:
        page = fetch(e["link"]) or ""
        app = next((n for n in json_ld(page) if n.get("@type") in ("SoftwareApplication", "Organization", "Product")
                    and n.get("name")), None)
        raw = html.unescape((app or {}).get("name") or e["title"]["rendered"])
        website = website_of((app or {}).get("url"))
        yield item(EMPLOYERRECORDS, e["link"], e["slug"], "ProviderProfile", {
            "name": clean_name(raw), "aliases": aliases_for(raw, website), "website": website, "services": ["Eor"],
        })


def generic_html(source: dict, sitemap: str | None, pattern: str, seed_pages: tuple[str, ...] = ()):
    """Identity-only adapter for review sites: name + vendor URL from JSON-LD (Review.itemReviewed, Organization),
    falling back to the breadcrumb's last item or the <title>."""

    def run(limit=None):
        urls = sitemap_urls(sitemap) if sitemap else []
        for seed in seed_pages:  # sites without a sitemap: collect links from listing pages
            page = fetch(seed) or ""
            urls += [urllib.parse.urljoin(seed, h) for h in re.findall(r'href="([^"]+)"', page)]
        urls = sorted({u.split("#")[0] for u in urls if re.search(pattern, u)})
        own = host_of(source["baseUrl"])
        for url in urls[:limit]:
            page = fetch(url)
            if not page:
                continue
            nodes = json_ld(page)
            name = website = None
            for n in nodes:
                reviewed = n.get("itemReviewed") if isinstance(n.get("itemReviewed"), dict) else None
                if reviewed and reviewed.get("name"):
                    name, website = reviewed["name"], reviewed.get("url")
                    break
            if not name:
                for n in nodes:
                    if n.get("@type") in ("Organization", "Corporation", "SoftwareApplication") and n.get("name") \
                            and host_of(n.get("url")) != own and not str(n.get("@id", "")).startswith(source["baseUrl"]):
                        name, website = n["name"], n.get("url")
                        break
            if not name:
                crumbs = next((n for n in nodes if n.get("@type") == "BreadcrumbList"), None)
                if crumbs and crumbs.get("itemListElement"):
                    name = crumbs["itemListElement"][-1].get("name")
            if not name:
                t = re.search(r"<title>(.*?)</title>", page, re.S)
                name = t and re.split(r"\s+(?:EOR|Review|review|pricing|Pricing|[|–-])\b", html.unescape(t.group(1)))[0]
            name = PAGE_WORDS.sub("", name or "").strip()
            if not name or len(name) > 80:
                continue
            website = website_of(website) if host_of(website) != own else None
            slug = url.rstrip("/").rsplit("/", 1)[-1]
            yield item(source, url, slug, "ProviderProfile", {
                "name": clean_name(name), "aliases": aliases_for(name, website), "website": website,
                "services": ["ContractorOfRecord"] if "contractor-of-record" in source["baseUrl"] else ["Eor"],
            })

    return run


def reviewed_org(page: str) -> dict | None:
    """The provider a review page is about: Review.itemReviewed (Organization or SoftwareApplication) in JSON-LD."""
    for n in json_ld(page):
        reviewed = n.get("itemReviewed")
        if isinstance(reviewed, dict) and reviewed.get("name"):
            return reviewed
    return None


COMPAREOR = {"key": "compareor", "name": "Compareor", "baseUrl": "https://www.compareor.com/", "format": "Html"}


def compareor(limit=None):
    """compareor.com provider reviews (177): Review.itemReviewed gives name, vendor URL and, when published, the EOR
    price as a UnitPriceSpecification 'per employee per month'. llms.txt says which ones are 'on quote'."""
    llms = fetch("https://www.compareor.com/llms.txt") or ""
    on_quote = set(re.findall(r"\((https://www\.compareor\.com/providers/[^)]+)\)[^\n]*EOR price on quote", llms))
    urls = [u for u in sitemap_urls("https://www.compareor.com/sitemap-reviews.xml")
            if re.fullmatch(r"https://www\.compareor\.com/providers/[^/]+", u)]
    for url in urls[:limit]:
        org = reviewed_org(fetch(url) or "")
        if not org:
            continue
        website = website_of(org.get("url"))
        prices = []
        offer = org.get("makesOffer") if isinstance(org.get("makesOffer"), dict) else {}
        spec = offer.get("priceSpecification") if isinstance(offer.get("priceSpecification"), dict) else {}
        unit = (spec.get("unitText") or "").lower()
        if spec.get("price") and spec.get("priceCurrency") and unit in ("per employee per month", "per contractor per month"):
            minor, currency = int(round(float(spec["price"]) * 100)), spec["priceCurrency"].upper()
            prices.append({"service": "Eor", "status": "Published", "amountMinor": minor, "currency": currency,
                           "amountUsdMinor": usd_minor(minor, currency),
                           "period": "PerEmployeeMonth" if "employee" in unit else "PerContractorMonth",
                           "billing": "Unknown", "isStartingPrice": True,
                           "asStated": f"from {currency} {spec['price']} {unit}", "sourceUrl": url, "verifiedOn": TODAY})
        elif url in on_quote:
            prices.append(quote_only("Eor", source_url=url, verified=TODAY))
        slug = url.rsplit("/", 1)[-1]
        yield item(COMPAREOR, url, slug, "ProviderProfile", {
            "name": clean_name(org["name"]), "aliases": aliases_for(org["name"], website), "website": website,
            "services": ["Eor"], "prices": prices,
        })


EMPLOYSOME = {"key": "employsome", "name": "Employsome", "baseUrl": "https://employsome.com/", "format": "Html"}


def employsome(limit=None):
    """employsome.com provider reviews (/review/<slug>/, ~176, many local EORs). Name from the breadcrumb; the
    'Visit Website' button is a same-site redirect (/<slug>) whose Location is the vendor's site. Identity only:
    its 'From $X /month' figure has no stated unit."""
    urls = [u for u in sitemap_urls("https://employsome.com/providers-sitemap.xml")
            if re.fullmatch(r"https://employsome\.com/review/[^/]+/", u)]
    for url in urls[:limit]:
        page = fetch(url)
        if not page:
            continue
        crumbs = next((n for n in json_ld(page) if n.get("@type") == "BreadcrumbList"), None)
        name = crumbs and crumbs.get("itemListElement") and crumbs["itemListElement"][-1].get("name")
        name = PAGE_WORDS.sub("", html.unescape(name or "")).strip()  # "Deel Review", "TriNet Review 2026: PEO ..."
        if not name or len(name) > 80:
            continue
        title = html.unescape((re.search(r"<title>(.*?)</title>", page, re.S) or [None, ""])[1])
        services = [svc for pattern, svc in SERVICE_WORDS if re.search(pattern, title, re.I)]  # PEO/payroll pages too
        link = re.search(r'href="(/[^"/]+/?)"[^>]*>\s*Visit Website', page) or re.search(
            r'href="(/[^"/]+/?)"\s+target="_blank"[^>]*>\s*Visit Website', page)
        website = None
        if link:
            target = redirect_target(urllib.parse.urljoin(url, link.group(1)))
            website = website_of(target) if target and host_of(target) != "employsome.com" else None
        slug = url.rstrip("/").rsplit("/", 1)[-1]
        yield item(EMPLOYSOME, url, slug, "ProviderProfile", {
            "name": clean_name(name), "aliases": aliases_for(name, website), "website": website, "services": services,
        })


CAPTERRA = {"key": "capterra", "name": "Capterra", "baseUrl": "https://www.capterra.com/", "format": "Html"}


def capterra(limit=None):
    """Capterra's 'EOR (Employer of Record) Software' category (ItemList JSON-LD, 2 pages of 25) and each product's
    AggregateRating. Name + Capterra rating only: Capterra links to vendors through a redirector robots.txt disallows."""
    base = "https://www.capterra.com/eor-employer-of-record-software/"
    entries = []
    for page_url in (base, base + "?page=2"):
        for n in json_ld(fetch(page_url) or ""):
            if n.get("@type") == "ItemList":
                entries += [e for e in n.get("itemListElement", []) if e.get("name") and e.get("url")]
    entries = dedupe(entries, lambda x: x["url"])
    names = {e["name"].lower() for e in entries}

    def company(name: str) -> str:  # "Deel Hire", "remoting.work for Employers": the company's own name
        return re.sub(r"\s+(hire|for employers)$", "", clean_name(name), flags=re.I)

    # A second product of a listed company (Deel Hire next to Deel) would overwrite that company's Capterra rating.
    entries = [e for e in entries if company(e["name"]).lower() == e["name"].lower() or company(e["name"]).lower() not in names]
    for e in entries[:limit]:
        url = urllib.parse.urljoin(base, e["url"])
        app = next((n for n in json_ld(fetch(url) or "") if n.get("@type") == "SoftwareApplication"), {})
        rating = app.get("aggregateRating") or {}
        ratings = []
        if rating.get("ratingValue") and rating.get("reviewCount"):
            ratings.append({"platform": "Capterra", "score": float(rating["ratingValue"]),
                            "scale": float(rating.get("bestRating") or 5), "reviewCount": int(rating["reviewCount"]),
                            "sourceUrl": url, "verifiedOn": TODAY})
        external_id = (re.search(r"/p/(\d+)/", url) or [None, None])[1]
        yield item(CAPTERRA, url, external_id, "ProviderProfile", {
            "name": clean_name(e["name"]), "services": ["Eor"], "aliases": aliases_for(e["name"], None, company(e["name"])),
            "ratings": ratings,
        })


EMPLOYBORDERLESS = {"key": "employborderless", "name": "Employ Borderless", "baseUrl": "https://employborderless.com/",
                    "format": "Html"}


def employborderless(limit=None):
    """employborderless.com provider reviews (/review/<slug>/; not -vs-, best-, -alternatives pages): itemReviewed
    gives name + vendor URL. Prices from /eor/cost.md, the table of each provider's published starting EOR price
    with the date it was checked."""
    prices: dict[str, dict] = {}
    for line in (fetch("https://employborderless.com/eor/cost.md") or "").splitlines():
        cells = [c.strip() for c in line.strip().strip("|").split("|")]
        if len(cells) == 4 and cells[3].startswith("https://employborderless.com/review/") \
                and "per employee per month" in cells[1]:
            m = re.search(r"\b([A-Z]{3}) ([\d,]+(?:\.\d+)?)", cells[1])
            checked = time.strptime(cells[2], "%B %d, %Y") if re.fullmatch(r"[A-Z][a-z]+ \d{1,2}, \d{4}", cells[2]) else None
            if m:
                minor, currency = int(round(float(m.group(2).replace(",", "")) * 100)), m.group(1)
                plan = (re.search(r"\((.+?) plan\)", cells[1]) or [None, None])[1]
                prices[cells[3]] = {"service": "Eor", "plan": plan, "status": "Published", "amountMinor": minor,
                                    "currency": currency, "amountUsdMinor": usd_minor(minor, currency),
                                    "period": "PerEmployeeMonth", "billing": "Unknown",
                                    "isStartingPrice": cells[1].lower().startswith("from"), "asStated": cells[1],
                                    "sourceUrl": cells[3],
                                    "verifiedOn": time.strftime("%Y-%m-%d", checked) if checked else None}
    urls = [u for u in sitemap_urls("https://employborderless.com/sitemap.xml")
            if re.fullmatch(r"https://employborderless\.com/review/[^/]+/", u)
            and not re.search(r"-vs-|/best-|-alternatives/|/cheapest-|/affordable-", u)]
    for url in urls[:limit]:
        org = reviewed_org(fetch(url) or "")
        if not org:
            continue
        website = website_of(org.get("url"))
        slug = url.rstrip("/").rsplit("/", 1)[-1]
        yield item(EMPLOYBORDERLESS, url, slug, "ProviderProfile", {
            "name": clean_name(org["name"]), "aliases": aliases_for(org["name"], website), "website": website,
            "services": ["Eor"], "prices": [prices[url]] if url in prices else [],
        })


ADAPTERS = {
    # Order matters: the API keeps the first value it sees for most fields, so the richest sources go first.
    "besteor": besteor,
    "eorselect": eorselect,
    "eorcompass": eorcompass,
    "eoroverview": eoroverview,
    "eordirectory": eordirectory,
    "employerrecords": employerrecords,
    "eorreviewhub": generic_html(
        {"key": "eorreviewhub", "name": "EOR Review Hub", "baseUrl": "https://eorreviewhub.com/", "format": "Html"},
        "https://eorreviewhub.com/sitemap.xml", r"/reviews/[^/]+/?$"),
    "eorlens": generic_html(
        {"key": "eorlens", "name": "EOR Lens", "baseUrl": "https://eorlens.com/", "format": "Html"},
        "https://eorlens.com/sitemap.xml", r"/providers/[^/]+$"),
    "eorprices": generic_html(
        {"key": "eorprices", "name": "EOR Prices", "baseUrl": "https://www.eorprices.com/", "format": "Html"},
        "https://www.eorprices.com/sitemap.xml", r"/providers/[^/]+$"),
    "employer-of-record-io": generic_html(
        {"key": "employer-of-record-io", "name": "Employer-of-Record.io", "baseUrl": "https://employer-of-record.io/",
         "format": "Html"}, "https://employer-of-record.io/sitemap-index.xml", r"/providers/[^/]+/?$"),
    "contractor-of-record": generic_html(
        {"key": "contractor-of-record", "name": "Contractor-of-Record.com", "baseUrl": "https://contractor-of-record.com/",
         "format": "Html"}, None, r"contractor-of-record\.com/companies/[^/]+/?$", ("https://contractor-of-record.com/",)),
    "compareor": compareor,
    "employborderless": employborderless,
    "employsome": employsome,
    "capterra": capterra,
    # eorhq.com: down ("back in early 2027"); add an adapter when it returns.
}


# ---------------------------------------------------------------------------------------------------------------------
# Send
# ---------------------------------------------------------------------------------------------------------------------


def put(api: str, key: str, body: dict) -> tuple[int, dict | str]:
    data = json.dumps(body).encode()
    req = urllib.request.Request(f"{api.rstrip('/')}/api/import/items", data=data, method="PUT", headers={
        "Content-Type": "application/json", "X-Import-Key": key, "User-Agent": USER_AGENT})
    for attempt in range(4):
        try:
            with urllib.request.urlopen(req, timeout=60) as resp:
                return resp.status, json.loads(resp.read())
        except urllib.error.HTTPError as e:
            text = e.read().decode(errors="replace")
            if e.code < 500:
                return e.code, text
        except Exception as e:  # noqa: BLE001
            text = str(e)
        time.sleep(2 ** attempt)
    return 0, text


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--source", default="all", help="adapter key, comma list, or 'all'")
    parser.add_argument("--list", action="store_true", help="list adapters and exit")
    parser.add_argument("--limit", type=int, help="max items per source (for a trial run)")
    parser.add_argument("--dry-run", metavar="FILE", help="write bodies to this JSONL file; send nothing")
    parser.add_argument("--api", help="base URL, e.g. http://localhost:5080 or https://eorprovider.com (required unless --dry-run)")
    args = parser.parse_args()

    if args.list:
        print("\n".join(ADAPTERS))
        return 0
    keys = list(ADAPTERS) if args.source == "all" else args.source.split(",")
    unknown = [k for k in keys if k not in ADAPTERS]
    if unknown:
        log(f"Unknown source(s) {unknown}. Use one of: {', '.join(ADAPTERS)}")
        return 2
    if not args.dry_run and not args.api:
        log("Pass --api (a local trial first, then production) or --dry-run.")
        return 2
    api_key = os.environ.get("X_IMPORT_KEY") or os.environ.get("X_Import_Key") or os.environ.get("IMPORT_API_KEY")
    if not args.dry_run and not api_key:
        log("Set X_IMPORT_KEY (or X_Import_Key) or use --dry-run.")
        return 2

    out = open(args.dry_run, "w", encoding="utf-8") if args.dry_run else None
    summary: dict[str, dict[str, int]] = {}
    provider_ids: set[int] = set()
    for key in keys:
        counts = summary.setdefault(key, {})
        log(f"== {key}")
        for body in ADAPTERS[key](args.limit):
            if out:
                out.write(json.dumps(body, ensure_ascii=False) + "\n")
                counts["built"] = counts.get("built", 0) + 1
                continue
            status, result = put(args.api, api_key, body)
            if status == 200:
                counts[result["status"]] = counts.get(result["status"], 0) + 1
                if result.get("providerId"):
                    provider_ids.add(result["providerId"])
            else:
                counts["failed"] = counts.get("failed", 0) + 1
                log(f"  FAILED {status} {body['url']}: {str(result)[:400]}")
        log(f"   {counts}")
    if out:
        out.close()
    print(json.dumps({"sources": summary, "distinctProvidersTouched": len(provider_ids)}, indent=2))
    return 1 if any(c.get("failed") for c in summary.values()) else 0


if __name__ == "__main__":
    sys.exit(main())
