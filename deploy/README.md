# Deployment

`main` → GitHub Actions (`.github/workflows/deploy.yml`) → build → self-contained `linux-x64` publish → copied over SSH to one DigitalOcean droplet → `systemctl restart eorprovider` → health check.
Pull requests only build. Tests never run in CI; run them locally before the PR.

```
Browser ─https─▶ Cloudflare (proxy, SSL "Full") ─https─▶ Caddy :443 (self-signed) ─▶ Kestrel 127.0.0.1:5000 ─▶ SQLite /var/lib/eorprovider
```

## One-time setup

### 1. Deploy SSH key (on your machine)

```bash
ssh-keygen -t ed25519 -C github-deploy -f eorprovider_deploy -N ""
```

- `eorprovider_deploy` (private) → GitHub secret `DEPLOY_SSH_PRIVATE_KEY`.
- `eorprovider_deploy.pub` (public) → paste into `deploy/cloud-init.yml` in place of the `ssh-ed25519 AAAA_REPLACE…` line.

### 2. DigitalOcean API token → `DIGITALOCEAN_ACCESS_TOKEN`

The workflow only reads the droplet list to find the droplet's IP, so the token needs one scope.

1. DigitalOcean control panel → **API** (left menu) → **Tokens** tab → **Generate New Token**.
2. Name: `github-eorprovider-deploy`. Expiration: 90 days or 1 year (set a reminder to rotate).
3. Scopes: **Custom Scopes** → tick **droplet → read** only.
4. **Generate Token**, copy it immediately (shown once) → GitHub secret `DIGITALOCEAN_ACCESS_TOKEN`.

### 3. Droplet

1. **Create → Droplets**: Ubuntu 24.04 LTS, Basic, Regular, the cheapest size (`s-1vcpu-512mb-10gb`, 512 MB / 10 GB).
2. Authentication: your own SSH key (for you, as root).
3. **Advanced options → Add initialized user data**: paste `deploy/cloud-init.yml` after replacing the public key and `example.com` with your domain.
4. Hostname: `eorprovider` (or set the `DROPLET_NAME` variable to whatever you choose).

### 4. Cloudflare API token → `CLOUDFLARE_API_TOKEN`

The workflow creates or updates one proxied `A` record pointing your domain at the droplet.

1. Cloudflare dashboard → profile icon (top right) → **My Profile** → **API Tokens** → **Create Token**.
2. Template **Edit zone DNS** → **Use template**.
3. Permissions: `Zone · DNS · Edit` (already set by the template).
4. Zone Resources: `Include · Specific zone · <your domain>`. Optionally restrict Client IP filtering and set a TTL (expiry).
5. **Continue to summary** → **Create Token**, copy it (shown once) → GitHub secret `CLOUDFLARE_API_TOKEN`.
6. Zone ID: your domain's **Overview** page → right sidebar **API** section → **Zone ID** → GitHub secret `CLOUDFLARE_ZONE_ID`.
7. Your domain → **SSL/TLS** → **Overview** → encryption mode **Full** (Caddy serves a self-signed cert; "Flexible" would cause a redirect loop).

### 5. GitHub secrets and variables

Repo → **Settings** → **Environments** → **New environment** `production` (optionally add yourself as a required reviewer to approve each deploy). Add these to that environment:

| Kind | Name | Value |
|---|---|---|
| Secret | `DIGITALOCEAN_ACCESS_TOKEN` | Step 2 |
| Secret | `CLOUDFLARE_API_TOKEN` | Step 4 |
| Secret | `CLOUDFLARE_ZONE_ID` | Step 4.6 |
| Secret | `DEPLOY_SSH_PRIVATE_KEY` | Full content of `eorprovider_deploy` (step 1), including the BEGIN/END lines |
| Secret (optional) | `DEPLOY_SSH_KNOWN_HOSTS` | Output of `ssh-keyscan <droplet-ip>` run once from your machine. Without it, the workflow trusts the host key on first contact every run. |
| Variable | `DOMAIN` | e.g. `eorprovider.com`. Empty = skip the DNS step. |
| Variable (optional) | `DROPLET_NAME` | Droplet name if not `eorprovider` |

The SSH user (`deploy`), app path (`/opt/eorprovider`) and port (`5000`) are fixed in the workflow and `cloud-init.yml`.

## Operations

```bash
ssh root@<ip> journalctl -u eorprovider -f        # app logs
ssh root@<ip> systemctl status eorprovider caddy
ssh root@<ip> sqlite3 /var/lib/eorprovider/eorprovider.db '.tables'
```

The SQLite file lives outside the app folder, so deploys never touch it. Back it up with DigitalOcean droplet backups or a cron `sqlite3 … ".backup …"`.
