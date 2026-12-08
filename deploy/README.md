# Deployment

`main` → GitHub Actions (`.github/workflows/deploy.yml`):

1. **build**: `dotnet build`, then a self-contained `linux-x64` publish (no .NET needed on the droplet). Pull requests stop here.
2. **deploy** (GitHub environment `production`):
   - finds the droplet's IP with `doctl`;
   - SSHes in as `root` with `DO_VM_ADMIN_PASS` and runs `deploy/setup.sh` (idempotent: Caddy, ufw, `eorprovider` system user, systemd unit);
   - if `DOMAIN` is set, points a proxied Cloudflare `A` record at the droplet;
   - uploads the build to `/opt/eorprovider`, restarts `eorprovider`, checks `/health`.

Tests never run in CI; run them locally before the PR.

```
Browser ─https─▶ Cloudflare (proxy, SSL "Full") ─https─▶ Caddy :443 (self-signed) ─▶ Kestrel 127.0.0.1:5000 ─▶ SQLite /var/lib/eorprovider
```

Without `DOMAIN`, Caddy serves plain HTTP on port 80 and the site is reachable at `http://<droplet-ip>/`.

## Secrets and variables (environment `production`)

| Kind | Name | Needed for |
|---|---|---|
| Secret | `DIGITALOCEAN_ACCESS_TOKEN` | Finding the droplet IP. Scope: **droplet: read** |
| Secret | `DO_VM_ADMIN_PASS` | Root SSH password of the droplet |
| Secret | `CLOUDFLARE_API_TOKEN` | DNS record. Template **Edit zone DNS**, scoped to your zone; add **Zone · Zone · Read** so the workflow can look up the zone ID |
| Secret (optional) | `CLOUDFLARE_ZONE_ID` | Skip the zone lookup (domain **Overview** page → **API** → Zone ID) |
| Variable | `DOMAIN` | e.g. `eorprovider.com`. Empty = no DNS step, HTTP by IP |
| Variable (optional) | `DROPLET_NAME` | Needed only if the account has more than one droplet |

### Tokens

- **DigitalOcean:** control panel → **API** → **Tokens** → **Generate New Token** → name, expiry → **Custom Scopes** → **droplet: read** → copy (shown once).
- **Cloudflare:** **My Profile** → **API Tokens** → **Create Token** → template **Edit zone DNS** → add permission **Zone · Zone · Read** → Zone Resources **Include · Specific zone · <your domain>** → create, copy (shown once). Then in the domain's **SSL/TLS** settings set encryption mode to **Full**.

## Hardening later (recommended)

Root password login over SSH is what this setup relies on today. When convenient: add an SSH key for deploys, switch the workflow to it, and set `PasswordAuthentication no` on the droplet.

## Operations

```bash
ssh root@<ip> journalctl -u eorprovider -f        # app logs
ssh root@<ip> systemctl status eorprovider caddy
ssh root@<ip> sqlite3 /var/lib/eorprovider/eorprovider.db '.tables'
```

The SQLite file lives outside the app folder, so deploys never touch it. Back it up with droplet backups or a cron `sqlite3 … ".backup …"`.
