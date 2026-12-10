#!/usr/bin/env bash
# One-time installation on the existing JajaRent VPS. Run with sudo.
set -euo pipefail
[[ "$EUID" -eq 0 ]] || { echo 'Run this script with sudo.' >&2; exit 1; }
root=/var/www/jajarent-api
script_dir="$(cd "$(dirname "$0")" && pwd)"
[[ -f "$root/current/publish/JajaRent.Api.dll" && -r /etc/jajarent/api.env ]] || {
  echo 'Publish the API and configure /etc/jajarent/api.env first.' >&2; exit 1;
}
vhost="$(readlink -f /etc/nginx/sites-enabled/jajarent-api)"
[[ -f "$vhost" ]] || { echo 'Existing JajaRent Nginx vhost was not found.' >&2; exit 1; }
stamp="$(date -u +%Y%m%dT%H%M%SZ)"
backup="/var/backups/jajarent/nginx-$stamp.conf"
cp -p "$vhost" "$backup"
if [[ -f /etc/systemd/system/jajarent-api.service ]]; then
  cp -p /etc/systemd/system/jajarent-api.service "/var/backups/jajarent/service-$stamp.conf"
fi
install -o root -g root -m 644 "$script_dir/jajarent-api.service.example" /etc/systemd/system/jajarent-api.service
systemctl daemon-reload
systemctl enable jajarent-api.service
systemctl restart jajarent-api.service
ready=false
for attempt in $(seq 1 30); do
  if [[ "$(curl -fsS --max-time 3 http://127.0.0.1:8080/health/ready 2>/dev/null)" == Healthy ]]; then ready=true; break; fi
  sleep 1
done
[[ "$ready" == true ]] || { echo 'API did not become ready; existing Nginx configuration retained.' >&2; exit 1; }
python3 - "$vhost" <<'PY'
from pathlib import Path
import re,sys
path=Path(sys.argv[1]); text=path.read_text()
placeholder=r'    location / \{\s*default_type application/json;\s*return 200 \'\{"status":"online","service":"JajaRent Gateway"\}\';\s*\}'
proxy='''    location / {
        proxy_pass http://127.0.0.1:8080;
        proxy_http_version 1.1;
        proxy_set_header Host $host;
        proxy_set_header X-Forwarded-For $remote_addr;
        proxy_set_header X-Forwarded-Proto $scheme;
        proxy_read_timeout 30s;
    }'''
if 'proxy_pass http://127.0.0.1:8080;' not in text:
 text,count=re.subn(placeholder,lambda _:proxy,text)
 if count != 1: raise SystemExit('Unexpected Nginx configuration; no changes made.')
 path.write_text(text)
PY
if ! nginx -t; then
  cp -p "$backup" "$vhost"
  echo 'Nginx validation failed; original configuration restored.' >&2
  exit 1
fi
if ! systemctl reload nginx; then
  cp -p "$backup" "$vhost"
  systemctl reload nginx || true
  exit 1
fi
# Reuse the existing PostgreSQL backup connection with the actual API database.
python3 - <<'PY'
from pathlib import Path
import configparser
path=Path('/etc/jajarent/pg_service.conf')
if path.exists():
 config=configparser.ConfigParser();config.read(path)
 if config.has_section('jajarent_backup'):
  config['jajarent_backup']['dbname']='jajarent_prod'
  config['jajarent_backup']['user']='jajarent_prod_user'
  with path.open('w') as file: config.write(file, space_around_delimiters=False)
PY
# GitHub Actions may restart this API only; no unrestricted sudo is needed.
sudoers="$(mktemp)"
trap 'rm -f "$sudoers"' EXIT
printf '%s\n' 'jajaadmin ALL=(root) NOPASSWD: /usr/bin/systemctl restart jajarent-api.service' > "$sudoers"
visudo -cf "$sudoers"
install -o root -g root -m 440 "$sudoers" /etc/sudoers.d/jajarent-api
[[ "$(curl -fsS --max-time 15 https://api.jajarent.com/health/ready)" == Healthy ]]
curl -fsS --max-time 15 https://api.jajarent.com/swagger/index.html >/dev/null
printf 'API ready: https://api.jajarent.com/swagger/index.html\n'
