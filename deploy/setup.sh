#!/usr/bin/env bash
# Idempotent droplet setup, run as root by .github/workflows/deploy.yml before every deploy.
# Usage: setup.sh [domain]   (no domain = plain HTTP on port 80)
set -euo pipefail

DOMAIN="${1:-}"
APP_USER=eorprovider
APP_DIR=/opt/eorprovider
DATA_DIR=/var/lib/eorprovider

export DEBIAN_FRONTEND=noninteractive
if ! command -v caddy > /dev/null || ! command -v ufw > /dev/null; then
  apt-get update -q
  apt-get install -y -q caddy ufw sqlite3
fi

id "$APP_USER" > /dev/null 2>&1 || useradd --system --no-create-home --shell /usr/sbin/nologin "$APP_USER"
install -d -o root -g root "$APP_DIR"
install -d -o "$APP_USER" -g "$APP_USER" "$DATA_DIR"

cat > /etc/systemd/system/eorprovider.service <<UNIT
[Unit]
Description=EOR Provider
After=network.target

[Service]
User=$APP_USER
WorkingDirectory=$APP_DIR
ExecStart=$APP_DIR/EorProvider.Api
Environment=ASPNETCORE_ENVIRONMENT=Production
Environment=ASPNETCORE_URLS=http://127.0.0.1:5000
Environment="ConnectionStrings__Default=Data Source=$DATA_DIR/eorprovider.db"
Restart=always
RestartSec=5

[Install]
WantedBy=multi-user.target
UNIT
systemctl daemon-reload
systemctl enable eorprovider > /dev/null 2>&1

# With a domain, Cloudflare (SSL mode "Full") terminates public TLS and Caddy serves a self-signed origin cert.
if [ -n "$DOMAIN" ]; then SITE="$DOMAIN"; TLS="tls internal"; else SITE=":80"; TLS=""; fi
cat > /etc/caddy/Caddyfile.new <<CADDY
$SITE {
  $TLS
  encode zstd gzip
  reverse_proxy 127.0.0.1:5000
}
CADDY
if ! cmp -s /etc/caddy/Caddyfile.new /etc/caddy/Caddyfile; then
  mv /etc/caddy/Caddyfile.new /etc/caddy/Caddyfile
  systemctl reload-or-restart caddy
else
  rm /etc/caddy/Caddyfile.new
fi

ufw allow OpenSSH > /dev/null
ufw allow 80/tcp > /dev/null
ufw allow 443/tcp > /dev/null
ufw --force enable > /dev/null
