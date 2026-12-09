#!/usr/bin/env bash
set -euo pipefail
for name in SSH_HOST SSH_USER SSH_PORT SSH_PRIVATE_KEY SSH_KNOWN_HOSTS DEPLOY_PATH APPROVED_MIGRATIONS_SHA256 GITHUB_SHA GITHUB_RUN_ID GITHUB_RUN_ATTEMPT; do
  [[ -n "${!name:-}" ]] || { printf 'Missing configuration: %s\n' "$name" >&2; exit 1; }
done
[[ "$SSH_HOST" =~ ^[A-Za-z0-9][A-Za-z0-9.-]*$ ]] || { echo 'Invalid SSH host' >&2; exit 1; }
[[ "$SSH_USER" =~ ^[a-z_][a-z0-9_-]*$ ]] || { echo 'Invalid SSH user' >&2; exit 1; }
[[ "$SSH_PORT" =~ ^[0-9]{1,5}$ ]] && ((10#$SSH_PORT >= 1 && 10#$SSH_PORT <= 65535)) || exit 1
[[ "$DEPLOY_PATH" =~ ^/[A-Za-z0-9_/-]+$ && "$DEPLOY_PATH" != / && "$DEPLOY_PATH" != */ ]] || { echo 'Use an absolute deployment path without spaces, dots or trailing slash' >&2; exit 1; }
[[ "$GITHUB_SHA" =~ ^[0-9a-f]{40}$ && "$GITHUB_RUN_ID" =~ ^[0-9]+$ && "$GITHUB_RUN_ATTEMPT" =~ ^[0-9]+$ ]] || exit 1
[[ "$APPROVED_MIGRATIONS_SHA256" =~ ^[0-9a-f]{64}$ ]] || { echo 'Review the migration SQL and configure its SHA-256 before deployment' >&2; exit 1; }
script_dir="$(cd "$(dirname "$0")" && pwd)"
repo_dir="$(git -C "$script_dir" rev-parse --show-toplevel)"
[[ "$(git -C "$repo_dir" rev-parse HEAD)" == "$GITHUB_SHA" ]] || { echo 'Checkout does not match the release commit' >&2; exit 1; }
actual_hash="$(sha256sum "$script_dir/migrations.sql" | cut -d ' ' -f 1)"
[[ "$actual_hash" == "$APPROVED_MIGRATIONS_SHA256" ]] || { echo 'Migration SQL changed; review the artifact before updating its approved hash' >&2; exit 1; }
umask 077
ssh_dir="$(mktemp -d)"
cleanup() {
  local status=$?
  if [[ -n "${deployment_agent_pid:-}" ]]; then ssh-agent -k >/dev/null 2>&1 || true; fi
  rm -rf "$ssh_dir"
  return "$status"
}
trap cleanup EXIT
printf '%s\n' "$SSH_PRIVATE_KEY" > "$ssh_dir/key"
printf '%s\n' "$SSH_KNOWN_HOSTS" > "$ssh_dir/known_hosts"
unset SSH_PRIVATE_KEY SSH_KNOWN_HOSTS
# An encrypted deployment key can be unlocked in an ephemeral agent. Neither the
# passphrase nor a decrypted private key is written to disk or command arguments.
if [[ -n "${SSH_KEY_PASSPHRASE:-}" ]]; then
  agent_environment="$(ssh-agent -s)"
  eval "$agent_environment" >/dev/null
  unset agent_environment
  deployment_agent_pid="$SSH_AGENT_PID"
  cat > "$ssh_dir/askpass" <<'ASKPASS'
#!/usr/bin/env bash
# Permit one attempt; a wrong passphrase must not retry indefinitely.
[[ ! -e "${0}.used" ]] || exit 1
: > "${0}.used"
printf '%s\n' "$SSH_KEY_PASSPHRASE"
ASKPASS
  chmod 700 "$ssh_dir/askpass"
  DISPLAY=jajarent SSH_ASKPASS="$ssh_dir/askpass" SSH_ASKPASS_REQUIRE=force ssh-add "$ssh_dir/key" </dev/null
fi
unset SSH_KEY_PASSPHRASE
ssh_options=(-i "$ssh_dir/key" -p "$SSH_PORT" -o BatchMode=yes -o IdentitiesOnly=yes -o StrictHostKeyChecking=yes -o "UserKnownHostsFile=$ssh_dir/known_hosts" -o ConnectTimeout=15)
release="$DEPLOY_PATH/releases/$GITHUB_SHA-$GITHUB_RUN_ID-$GITHUB_RUN_ATTEMPT"
target="$SSH_USER@$SSH_HOST"
# Archive only committed source: no working-tree .env, build output or credentials.
# Remote interpolated arguments are restricted to shell-safe alphabets above.
git -C "$repo_dir" archive --format=tar.gz "$GITHUB_SHA" backend | \
  ssh "${ssh_options[@]}" "$target" "umask 077; mkdir -p '$release' && tar -xzf - -C '$release'"
ssh "${ssh_options[@]}" "$target" \
  "cd '$release' && env DEPLOY_ROOT='$DEPLOY_PATH' RELEASE_SHA='$GITHUB_SHA' EXPECTED_MIGRATIONS_SHA256='$actual_hash' bash backend/deploy/release.sh"
if [[ -n "${GITHUB_STEP_SUMMARY:-}" ]]; then
  printf 'Native server release deployed and verified: `%s`\n' "$GITHUB_SHA" >> "$GITHUB_STEP_SUMMARY"
fi
