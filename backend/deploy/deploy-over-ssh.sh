#!/usr/bin/env bash
set -euo pipefail
# GitHub values are passed as environment data, never interpolated into workflow shell code.
for name in SSH_HOST SSH_USER SSH_PORT SSH_PRIVATE_KEY SSH_KNOWN_HOSTS DEPLOY_PATH JAJARENT_IMAGE APPROVED_MIGRATIONS_SHA256 GITHUB_SHA GITHUB_RUN_ID GITHUB_RUN_ATTEMPT; do
  [[ -n "${!name:-}" ]] || { printf 'Missing configuration: %s\n' "$name" >&2; exit 1; }
done
[[ "$SSH_HOST" =~ ^[A-Za-z0-9][A-Za-z0-9.-]*$ ]] || { echo 'Invalid SSH host' >&2; exit 1; }
[[ "$SSH_USER" =~ ^[a-z_][a-z0-9_-]*$ ]] || { echo 'Invalid SSH user' >&2; exit 1; }
[[ "$SSH_PORT" =~ ^[0-9]{1,5}$ ]] && ((10#$SSH_PORT >= 1 && 10#$SSH_PORT <= 65535)) || exit 1
[[ "$DEPLOY_PATH" =~ ^/[A-Za-z0-9_/-]+$ && "$DEPLOY_PATH" != / && "$DEPLOY_PATH" != */ ]] || { echo 'Use an absolute deployment path without spaces, dots or trailing slash' >&2; exit 1; }
[[ "$GITHUB_SHA" =~ ^[0-9a-f]{40}$ && "$GITHUB_RUN_ID" =~ ^[0-9]+$ && "$GITHUB_RUN_ATTEMPT" =~ ^[0-9]+$ ]] || exit 1
[[ "$JAJARENT_IMAGE" =~ ^ghcr.io/[a-z0-9._/-]+@sha256:[0-9a-f]{64}$ ]] || { echo 'An immutable GHCR image digest is required' >&2; exit 1; }
[[ "$APPROVED_MIGRATIONS_SHA256" =~ ^[0-9a-f]{64}$ ]] || { echo 'Review the migration SQL and configure its SHA-256 before deployment' >&2; exit 1; }
script_dir="$(cd "$(dirname "$0")" && pwd)"
actual_hash="$(sha256sum "$script_dir/migrations.sql" | cut -d ' ' -f 1)"
[[ "$actual_hash" == "$APPROVED_MIGRATIONS_SHA256" ]] || { echo 'Migration SQL has changed; review the new deployment artifact before updating its approved hash' >&2; exit 1; }
umask 077
ssh_dir="$(mktemp -d)"
trap 'rm -rf "$ssh_dir"' EXIT
printf '%s\n' "$SSH_PRIVATE_KEY" > "$ssh_dir/key"
printf '%s\n' "$SSH_KNOWN_HOSTS" > "$ssh_dir/known_hosts"
# Drop private material from the environment inherited by ssh/tar.
unset SSH_PRIVATE_KEY SSH_KNOWN_HOSTS
ssh_options=(-i "$ssh_dir/key" -p "$SSH_PORT" -o BatchMode=yes -o IdentitiesOnly=yes -o StrictHostKeyChecking=yes -o "UserKnownHostsFile=$ssh_dir/known_hosts" -o ConnectTimeout=15)
release="$DEPLOY_PATH/releases/$GITHUB_SHA-$GITHUB_RUN_ID-$GITHUB_RUN_ATTEMPT"
target="$SSH_USER@$SSH_HOST"
# All remote interpolated values were restricted to shell-safe alphabets above.
tar -C "$script_dir" -czf - release.sh compose.production.yaml migrations.sql |
  ssh "${ssh_options[@]}" "$target" "umask 077; mkdir -p '$release' && tar -xzf - -C '$release'"
ssh "${ssh_options[@]}" "$target" \
  "cd '$release' && env DEPLOY_ROOT='$DEPLOY_PATH' JAJARENT_IMAGE='$JAJARENT_IMAGE' EXPECTED_MIGRATIONS_SHA256='$actual_hash' bash ./release.sh"
if [[ -n "${GITHUB_STEP_SUMMARY:-}" ]]; then
  printf 'Deployed and verified: `%s`\n' "$JAJARENT_IMAGE" >> "$GITHUB_STEP_SUMMARY"
fi
