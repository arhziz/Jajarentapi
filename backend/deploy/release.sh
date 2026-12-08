#!/usr/bin/env bash
# Executed in an immutable release directory on the verified Ubuntu VPS.
set -euo pipefail
umask 077
: "${JAJARENT_IMAGE:?Set the immutable GHCR image digest}"
: "${DEPLOY_ROOT:?Set the dedicated deployment directory}"
: "${EXPECTED_MIGRATIONS_SHA256:?Set the reviewed SQL hash}"
[[ "$JAJARENT_IMAGE" =~ ^ghcr.io/[a-z0-9._/-]+@sha256:[0-9a-f]{64}$ ]] || exit 1
requested_image="$JAJARENT_IMAGE"
: "${DEPLOY_CONFIG:=/etc/jajarent/deploy.env}"
[[ -r "$DEPLOY_CONFIG" ]] || { echo 'Missing protected server deployment configuration' >&2; exit 1; }
# This is trusted operator-owned configuration, not a file supplied by the repository.
set -a
source "$DEPLOY_CONFIG"
set +a
export JAJARENT_IMAGE="$requested_image"
: "${PGSERVICE:?Set the libpq backup connection service}"
: "${BACKUP_DIR:?Set a protected backup directory outside the repository}"
: "${API_ORIGIN:?Set the verified HTTPS API origin}"
: "${LOCAL_HEALTH_URL:?Set the loopback readiness URL with an allowed hostname}"
: "${PGSERVICEFILE:?Set a protected libpq service file}"
: "${PGPASSFILE:?Set a protected libpq password file}"
[[ "$API_ORIGIN" == https://* ]] || exit 1
[[ "$LOCAL_HEALTH_URL" == http://127.0.0.1:*/* || "$LOCAL_HEALTH_URL" == http://localhost:*/* ]] || exit 1
actual_hash="$(sha256sum migrations.sql | cut -d ' ' -f 1)"
[[ "$actual_hash" == "$EXPECTED_MIGRATIONS_SHA256" ]] || { echo 'Migration SQL checksum mismatch' >&2; exit 1; }
for tool in docker pg_dump pg_restore curl flock; do command -v "$tool" >/dev/null || { printf 'Missing server tool: %s\n' "$tool" >&2; exit 1; }; done
mkdir -p "$DEPLOY_ROOT" "$BACKUP_DIR"
exec 9>"$DEPLOY_ROOT/deployment.lock"
flock -n 9 || { echo 'Another server deployment is already running' >&2; exit 1; }
compose=(docker compose -p jajarent-api -f compose.production.yaml)
"${compose[@]}" config --quiet
previous_id="$("${compose[@]}" ps --all --quiet api)"
previous_image=''
if [[ -n "$previous_id" ]]; then
  previous_image="$(docker inspect --format '{{.Config.Image}}' "$previous_id")"
fi
printf '%s\n' "$previous_image" > previous-image.txt
backup="$BACKUP_DIR/jajarent-$(date -u +%Y%m%dT%H%M%SZ)-$$.dump"
# Credentials stay in libpq files and never appear in command arguments/output.
pg_dump --format=custom --file="$backup"
pg_restore --list "$backup" >/dev/null
# Preconfigure read-only GHCR authentication on the server for a private package.
"${compose[@]}" pull api migrate
"${compose[@]}" run --rm --no-deps migrate --migrate --seed
wait_ready() {
  local expected="$1" container=''
  for attempt in $(seq 1 30); do
    container="$("${compose[@]}" ps --quiet api)"
    if [[ -n "$container" ]] && [[ "$(docker inspect --format '{{.Config.Image}}' "$container")" == "$expected" ]] &&
      curl --fail --silent --show-error --connect-timeout 3 --max-time 5 "$LOCAL_HEALTH_URL" >/dev/null 2>&1 &&
      curl --fail --silent --show-error --connect-timeout 3 --max-time 5 "${API_ORIGIN%/}/health/ready" >/dev/null 2>&1; then
      return 0
    fi
    sleep 2
  done
  return 1
}
rollback() {
  if [[ -z "$previous_image" ]]; then
    echo 'First deployment failed; no previous API image exists. Database backup retained.' >&2
    return 1
  fi
  export JAJARENT_IMAGE="$previous_image"
  if "${compose[@]}" up -d --no-deps api && wait_ready "$previous_image"; then
    echo 'Previous API image restored. Database schema and backup retained.' >&2
  else
    echo 'Image rollback needs operator attention. Database backup retained.' >&2
  fi
  return 1
}
if ! "${compose[@]}" up -d --no-deps api; then rollback; exit 1; fi
if ! wait_ready "$requested_image"; then rollback; exit 1; fi
printf '%s\n' "$requested_image" > "$DEPLOY_ROOT/current-image.tmp"
mv "$DEPLOY_ROOT/current-image.tmp" "$DEPLOY_ROOT/current-image.txt"
printf 'Healthy release: %s\n' "$requested_image"
