#!/usr/bin/env bash
# Native .NET deployment; no Docker or container registry is used on the server.
set -euo pipefail
umask 077
: "${DEPLOY_ROOT:?Set the dedicated deployment directory}"
: "${RELEASE_SHA:?Set the exact source commit}"
: "${EXPECTED_MIGRATIONS_SHA256:?Set the reviewed SQL hash}"
[[ "$RELEASE_SHA" =~ ^[0-9a-f]{40}$ ]] || exit 1
release_dir="$(pwd -P)"
[[ "$release_dir" == "$DEPLOY_ROOT/releases/"* ]] || { echo 'Run from a release directory under DEPLOY_ROOT' >&2; exit 1; }
: "${DEPLOY_CONFIG:=/etc/jajarent/deploy.env}"
# Optional overrides; the existing VPS needs only api.env and its libpq backup files.
if [[ -f "$DEPLOY_CONFIG" ]]; then
  set -a
  source "$DEPLOY_CONFIG"
  set +a
fi
: "${PGSERVICE:=jajarent_backup}"
: "${BACKUP_DIR:=/var/backups/jajarent}"
: "${API_ORIGIN:=https://api.jajarent.com}"
: "${LOCAL_HEALTH_URL:=http://127.0.0.1:8080/health/ready}"
: "${PGSERVICEFILE:=/etc/jajarent/pg_service.conf}"
: "${PGPASSFILE:=/etc/jajarent/pgpass}"
export PGSERVICE PGSERVICEFILE PGPASSFILE
: "${JAJARENT_API_ENV:=/etc/jajarent/api.env}"
: "${JAJARENT_MIGRATION_ENV:=$JAJARENT_API_ENV}"
: "${DATA_PROTECTION_PATH:=/var/lib/jajarent/keys}"
export DATA_PROTECTION_PATH
: "${SERVICE_NAME:=jajarent-api.service}"
[[ "$SERVICE_NAME" == jajarent-api.service ]] || { echo 'This deployer only manages jajarent-api.service' >&2; exit 1; }
[[ "$API_ORIGIN" == https://* || "$API_ORIGIN" == http://* ]] || exit 1
[[ "$LOCAL_HEALTH_URL" == http://127.0.0.1:*/* || "$LOCAL_HEALTH_URL" == http://localhost:*/* ]] || exit 1
[[ -r "$JAJARENT_API_ENV" && -r "$JAJARENT_MIGRATION_ENV" && -d "$DATA_PROTECTION_PATH" ]] || { echo 'Runtime, migration configuration or persisted key directory is missing' >&2; exit 1; }
actual_hash="$(sha256sum backend/deploy/migrations.sql | cut -d ' ' -f 1)"
[[ "$actual_hash" == "$EXPECTED_MIGRATIONS_SHA256" ]] || { echo 'Migration SQL checksum mismatch' >&2; exit 1; }
for tool in dotnet python3 pg_dump pg_restore curl flock systemctl sudo; do command -v "$tool" >/dev/null || { printf 'Missing server tool: %s\n' "$tool" >&2; exit 1; }; done
[[ "$(dotnet --list-sdks)" == *10.0.* ]] || { echo 'Install the .NET 10 SDK on the server before deploying' >&2; exit 1; }
mkdir -p "$DEPLOY_ROOT" "$BACKUP_DIR"
exec 9>"$DEPLOY_ROOT/deployment.lock"
flock -n 9 || { echo 'Another server deployment is already running' >&2; exit 1; }
if [[ -e "$DEPLOY_ROOT/current" && ! -L "$DEPLOY_ROOT/current" ]]; then
  echo 'Refusing to replace an existing non-symlink current directory' >&2; exit 1
fi
previous=''
if [[ -L "$DEPLOY_ROOT/current" ]]; then
  previous="$(readlink -f "$DEPLOY_ROOT/current")"
  [[ "$previous" == "$DEPLOY_ROOT/releases/"* && -d "$previous/publish" ]] || { echo 'Previous release path is invalid' >&2; exit 1; }
fi
printf '%s\n' "$previous" > previous-release.txt
# Build in the new release directory while the previous service keeps running.
(
  # Build workers may outlive this shell; only the parent deployer owns the lock.
  exec 9>&-
  cd backend
  dotnet restore src/JajaRent.Api/JajaRent.Api.csproj --locked-mode
  dotnet publish src/JajaRent.Api/JajaRent.Api.csproj -c Release --no-restore --output "$release_dir/publish" /p:UseAppHost=false
)
# Back up exactly the same database used by runtime and migration configuration.
backup="$BACKUP_DIR/jajarent-$(date -u +%Y%m%dT%H%M%SZ)-$$.dump"
pg_dump --format=custom --file="$backup"
pg_restore --list "$backup" >/dev/null
(
  exec 9>&-
  cd publish
  python3 ../backend/deploy/run-with-env.py "$JAJARENT_MIGRATION_ENV" dotnet JajaRent.Api.dll --migrate --seed
)
activate() {
  local path="$1"
  ln -s "$path" "$DEPLOY_ROOT/current.next.$$" || return 1
  mv -Tf "$DEPLOY_ROOT/current.next.$$" "$DEPLOY_ROOT/current" || return 1
  sudo -n systemctl restart "$SERVICE_NAME"
}
wait_ready() {
  for attempt in $(seq 1 30); do
    if systemctl is-active --quiet "$SERVICE_NAME" &&
      [[ "$(curl --fail --silent --show-error --connect-timeout 3 --max-time 5 "$LOCAL_HEALTH_URL" 2>/dev/null)" == Healthy ]] &&
      [[ "$(curl --fail --silent --show-error --connect-timeout 3 --max-time 5 "${API_ORIGIN%/}/health/ready" 2>/dev/null)" == Healthy ]]; then
      return 0
    fi
    sleep 2
  done
  return 1
}
rollback() {
  if [[ -z "$previous" ]]; then
    echo 'First deployment failed; no previous API release exists. Database backup retained.' >&2
    return 1
  fi
  if activate "$previous" && wait_ready; then
    echo 'Previous API release restored. Database schema and backup retained.' >&2
  else
    echo 'Release rollback needs operator attention. Database backup retained.' >&2
  fi
  return 1
}
if ! activate "$release_dir"; then rollback; exit 1; fi
if ! wait_ready; then rollback; exit 1; fi
printf '%s\n' "$RELEASE_SHA" > "$DEPLOY_ROOT/current-commit.tmp"
mv "$DEPLOY_ROOT/current-commit.tmp" "$DEPLOY_ROOT/current-commit.txt"
printf 'Healthy native release: %s\n' "$RELEASE_SHA"
