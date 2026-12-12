# Deployment

`main` → GitHub Actions (`.github/workflows/deploy.yml`):

1. **build**: `dotnet build`, then a self-contained `linux-x64` publish (no .NET needed on the droplet). Pull requests stop here.
2. **deploy** (GitHub environment `production`):
   - finds the droplet's IP with `doctl`;
   - SSHes in as `root` with `DO_VM_ADMIN_PASS` and runs `deploy/setup.sh` (idempotent: Caddy, ufw, Fail2Ban for SSH, `eorprovider` system user, systemd unit, data protection keys dir `/var/lib/eorprovider/keys` so admin logins survive deploys);
   - writes the optional app config to `/etc/eorprovider/env` (read by the unit via `EnvironmentFile=-`): the `IMPORT_API_KEY` and `ADMIN_PATH` secrets and the `GA_MEASUREMENT_ID` variable, each only if set (an invalid `GA_MEASUREMENT_ID` or `ADMIN_PATH` fails the deploy); with none set it removes that file, so deleting a secret closes the import endpoint or the admin pages on the next deploy;
   - backs up the SQLite DB (if it exists) with `sqlite3 .backup` (or a copy while the service is stopped, if `sqlite3` is missing) to `/var/lib/eorprovider/eorprovider.db.<UTC timestamp>.bak`, keeping the 5 latest;
   - if `DOMAIN` is set, points a proxied Cloudflare `A` record at the droplet;
   - uploads the build to `/opt/eorprovider`, restarts `eorprovider`, checks `/health`.

Tests never run in CI; run them locally before the PR.

```
Browser ─https─▶ Cloudflare (proxy, SSL "Full") ─https─▶ Caddy :443 (self-signed) ─▶ Kestrel 127.0.0.1:5000 ─▶ SQLite /var/lib/eorprovider
```

**Rate limiting:** `GET /api/providers` and `GET /api/providers/{slug}` allow `RateLimit:PermitPerMinute` (default 60) requests per minute per client IP, then return `429` with `Retry-After`; admin login attempts are limited to 10 per minute per client IP. The client IP is Cloudflare's `CF-Connecting-IP`; Caddy strips that header from any request not coming from Cloudflare's IP ranges (fetched on every deploy), so it can't be spoofed by hitting the droplet directly. Optionally add a Cloudflare WAF rate limiting rule on `/api/*` as the first line of defence.

## Secrets and variables (environment `production`)

| Kind | Name | Needed for |
|---|---|---|
| Secret | `DIGITALOCEAN_ACCESS_TOKEN` | Finding the droplet IP. Scope: **droplet: read** |
| Secret | `DO_VM_ADMIN_PASS` | Root SSH password of the droplet |
| Secret | `CLOUDFLARE_API_TOKEN` | DNS record. Template **Edit zone DNS**, scoped to your zone; add **Zone · Zone · Read** so the workflow can look up the zone ID |
| Secret (optional) | `CLOUDFLARE_ZONE_ID` | Skip the zone lookup (domain **Overview** page → **API** → Zone ID) |
| Variable (optional) | `DOMAIN` | Defaults to `eorprovider.com` (set in the workflow); override here if it changes |
| Variable (optional) | `DROPLET_NAME` | Needed only if the account has more than one droplet |
| Secret (optional) | `IMPORT_API_KEY` | Opens `PUT /api/import/items` and the whole admin API under `/api/admin` (read, create, edit, hide and delete providers; admin OpenAPI at `/api/admin/openapi.json`), header `X-Import-Key` or `Authorization: Bearer <key>`; also opens the admin MCP server at `/api/admin/mcp`. Written to `/etc/eorprovider/env` (root, mode 600) as `Import__ApiKey`; without it the file is removed and the endpoint returns 404. Use letters and digits only (e.g. `openssl rand -hex 32`) |
| Secret (optional) | `ADMIN_PATH` | Secret URL prefix of the admin panel (provider create/edit/delete): pages live at `https://<domain>/<ADMIN_PATH>/`, login with the `IMPORT_API_KEY` value. Written to `/etc/eorprovider/env` as `Admin__Path`. 8-64 letters, digits, `-` or `_` (e.g. `openssl rand -hex 12`), not a path the site uses (`api`, `providers`, ...); an invalid value fails the deploy. Without it (or without `IMPORT_API_KEY`) there is no admin panel. Never put it in robots.txt or links |
| Variable (optional) | `GA_MEASUREMENT_ID` | Google Analytics 4 measurement ID (public, e.g. `G-XXXXXXX`). Written to `/etc/eorprovider/env` as `Analytics__GaMeasurementId`; the site then loads GA only after the visitor accepts the cookie banner (Consent Mode v2, basic). Without it no analytics code is rendered; an invalid ID fails the deploy. To see the `provider` parameter of the `provider_website_click` event in reports, register it as a custom dimension in GA |

### Tokens

- **DigitalOcean:** control panel → **API** → **Tokens** → **Generate New Token** → name, expiry → **Custom Scopes** → **droplet: read** → copy (shown once).
- **Cloudflare:** **My Profile** → **API Tokens** → **Create Token** → template **Edit zone DNS** → add permission **Zone · Zone · Read** → Zone Resources **Include · Specific zone · <your domain>** → create, copy (shown once). Then in the domain's **SSL/TLS** settings set encryption mode to **Full**.

## Hardening later (recommended)

Root password login over SSH is what this setup relies on today. When convenient: add an SSH key for deploys, switch the workflow to it, and set `PasswordAuthentication no` on the droplet.

## Connect Claude to the admin MCP

With `IMPORT_API_KEY` set, the admin MCP server at `https://<domain>/api/admin/mcp` (Streamable HTTP) exposes the admin
API as `admin_*` tools. It is not listed anywhere public; without the key it answers 404, with a wrong key 401.

- Claude (web/desktop): **Settings > Connectors > Add custom connector**, URL `https://<domain>/api/admin/mcp`, request
  header `Authorization` = `Bearer <IMPORT_API_KEY>`. Never put the key in the URL.
- Scheduled tasks run unattended: in the connector's tool permissions set the write tools to **Always allow**.
- Claude Code: an `http` server in `.mcp.json` with the same URL and header (key from an environment variable).
- How to add and recheck providers with it: `.claude/skills/provider-data/SKILL.md`.

## Operations

```bash
ssh root@<ip> journalctl -u eorprovider -f        # app logs
ssh root@<ip> systemctl status eorprovider caddy
ssh root@<ip> sqlite3 /var/lib/eorprovider/eorprovider.db '.tables'
```

The SQLite file lives outside the app folder, so deploys never touch it. Each deploy keeps a `.backup` copy next to it (latest 5); for off-droplet copies use droplet backups.
