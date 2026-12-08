#!/usr/bin/env bash
# Idempotent droplet setup, run as root by .github/workflows/deploy.yml before every deploy.
# Usage: setup.sh [domain]   (no domain = plain HTTP on port 80)
set -euo pipefail

DOMAIN="${1:-}"
APP_USER=eorprovider
APP_DIR=/opt/eorprovider
DATA_DIR=/var/lib/eorprovider
CONFIG_DIR=/etc/eorprovider

export DEBIAN_FRONTEND=noninteractive
if ! command -v caddy > /dev/null || ! command -v ufw > /dev/null || ! command -v fail2ban-client > /dev/null; then
  apt-get update -q
  apt-get install -y -q caddy ufw sqlite3 fail2ban
fi

id "$APP_USER" > /dev/null 2>&1 || useradd --system --no-create-home --shell /usr/sbin/nologin "$APP_USER"
install -d -o root -g root "$APP_DIR"
install -d -o "$APP_USER" -g "$APP_USER" "$DATA_DIR"
# App secrets (e.g. Import__ApiKey) live in $CONFIG_DIR/env, written by the workflow; never in the unit file or the repo.
install -d -m 700 -o root -g root "$CONFIG_DIR"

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
EnvironmentFile=-$CONFIG_DIR/env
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

# Fail2Ban: ban an IP for 1 hour after 5 failed SSH logins in 10 minutes.
# Deploys log in with the correct password, so they never count as failures.
cat > /etc/fail2ban/jail.d/sshd.local.new <<JAIL
[sshd]
enabled  = true
backend  = systemd
maxretry = 5
findtime = 10m
bantime  = 1h
JAIL
if ! cmp -s /etc/fail2ban/jail.d/sshd.local.new /etc/fail2ban/jail.d/sshd.local; then
  mv /etc/fail2ban/jail.d/sshd.local.new /etc/fail2ban/jail.d/sshd.local
  systemctl enable fail2ban > /dev/null 2>&1
  systemctl restart fail2ban
else
  rm /etc/fail2ban/jail.d/sshd.local.new
fi
