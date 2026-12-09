# Native GitHub Actions deployment

Repository: [arhziz/Jajarentapi](https://github.com/arhziz/Jajarentapi).

Your laptop does not need the .NET 10 SDK. GitHub installs it for CI, and the VPS needs it to build the release. Production uses a native ASP.NET Core process managed by systemd. There is no Docker build, container registry publication or Docker dependency on the VPS. The isolated PostGIS service used by GitHub's integration tests runs only on GitHub's runner. Existing Docker files are optional local-development tooling.

## Verified server inventory

Read-only SSH inspection on 2026-12-09 found:

- Host `104.207.66.64`, user `jajaadmin`, Ubuntu 24.04.
- ASP.NET Core and .NET runtime 10.0.15 at `/usr/bin/dotnet`; no SDK listed.
- PostgreSQL 16 running on loopback port 5432. PostGIS availability and application database access still need verification.
- Nginx already has the `api.jajarent.com` HTTPS certificate and HTTP redirect. Its API location currently returns a gateway placeholder instead of proxying an application.
- No JajaRent systemd service and no listener on port 8080 were found.
- `/var/www/html` exists. The dedicated API deployment directory under `/var` has not been confirmed.
- SSH works with the local key after unlocking it. Administrative commands require a sudo password; no server files were modified by this inspection.

## Workflow

Pull requests and pushes to `main` restore locked NuGet dependencies, build, run unit/integration tests, compare EF-generated SQL with the committed migration script, and test release failure handling. Official Actions are pinned to commits.

After CI passes, deployment runs only for a push with repository variable `DEPLOY_ENABLED=true`, or a manual run from `main` with `deploy` selected. GitHub transfers committed backend source to `DEPLOY_PATH/releases/<commit>-<run>-<attempt>`. Local `.env` files and build output are excluded by `git archive`.

On the VPS, a deployment lock serializes releases. The script restores/publishes in the new release directory, takes a PostgreSQL backup and validates its catalog, migrates/seeds with the migration identity, switches the `current` symlink, and restarts only `jajarent-api.service`. Loopback and public HTTPS readiness must both return `Healthy`, so an Nginx placeholder cannot pass. Failed activation/readiness attempts to restore the prior release and still fails the job. The schema is not rolled back automatically.

## SSH key and GitHub configuration

Keep the private key off the server and out of source control. Its public key belongs in `jajaadmin`'s `~/.ssh/authorized_keys`; the existing key already authenticates when unlocked. For local access, run `ssh-add --apple-use-keychain ~/.ssh/jajarent_admin` and enter the passphrase in Terminal.

Create the GitHub environment **production**, restrict it to `main`, and add these environment secrets:

| Secret | Value |
|---|---|
| `SSH_HOST` | `104.207.66.64` |
| `SSH_USER` | `jajaadmin` |
| `SSH_PRIVATE_KEY` | Contents of the local private deployment key, entered directly into GitHub Secrets |
| `SSH_KEY_PASSPHRASE` | Key passphrase; omit only for an unencrypted key |
| `SSH_KNOWN_HOSTS` | Verified OpenSSH known_hosts entry for this server |

The workflow unlocks an encrypted key through an ephemeral SSH agent and askpass helper; it does not write the passphrase or decrypted key to disk. The agent and temporary key files are removed on exit. Verify the server host-key fingerprint using a trusted console before configuring known_hosts; do not disable host-key checking.

Add these **production environment variables**:

| Variable | Value |
|---|---|
| `SSH_PORT` | `22` (default) |
| `DEPLOY_PATH` | Confirm the full dedicated absolute path under `/var`, for example `/var/www/jajarent-api`; no spaces, dots or trailing slash |
| `APPROVED_MIGRATIONS_SHA256` | SHA-256 of reviewed `backend/deploy/migrations.sql`, displayed in CI summary |

The initial script's hash is `e184f5cacf477dbeec8a1c37075fca2ed3d03b05bb34e9b3db56b9b274c2c91c`. Review it against the intended database before configuring the variable. When migrations change, review the new SQL and update the hash.

Keep **repository variable** `DEPLOY_ENABLED` unset or `false` until server setup and a first manual deployment succeed. This must be a repository variable because job eligibility is evaluated before environment variables are loaded. Application and database credentials stay in protected files on the VPS.

See [GitHub's secrets instructions](https://docs.github.com/en/actions/how-tos/write-workflows/choose-what-workflows-do/use-secrets) for adding secrets through the UI or CLI. Do not paste private keys or passphrases into source files or command arguments.

## One-time server setup

An administrator must perform these steps after the exact API directory is confirmed. Preserve the existing website and Nginx certificate configuration.

1. Install the **.NET 10 SDK**, using the appropriate Ubuntu package source from [Microsoft's Ubuntu installation instructions](https://learn.microsoft.com/en-us/dotnet/core/install/linux-ubuntu-install). The runtime alone cannot build. Verify `dotnet --list-sdks` and `dotnet --list-runtimes`. Install `python3`, `curl`, `util-linux` (flock), PostgreSQL 16 client tools and PostGIS for PostgreSQL 16 if absent. The server needs outbound NuGet access.
2. Create the dedicated deployment directory and `/var/backups/jajarent`, owned by `jajaadmin` with mode 0700. Create `/etc/jajarent` protected from other users, and `/var/lib/jajarent/keys` owned by `jajaadmin` with mode 0700. Preserve and back up this key ring across releases.
3. Create `/etc/jajarent/api.env` and `/etc/jajarent/migration.env`, readable by `jajaadmin`, mode 0600. Use the [backend configuration reference](../README.md), with real PostgreSQL/provider configuration. Both must target the same database; the migration identity needs schema/PostGIS privileges. Set `ASPNETCORE_ENVIRONMENT=Production`, `ASPNETCORE_URLS=http://127.0.0.1:8080`, `AllowedHosts=api.jajarent.com;127.0.0.1;localhost`, and `DataProtection__KeyPath=/var/lib/jajarent/keys`. Use approved policy, a random JWT signing key, SMTP and R2 settings. Production rejects development mock/pickup adapters. Keep disabled features disabled until configured.
4. Use one `KEY=value` per line in both environment files. Values can be enclosed in matching quotes; avoid multiline values, escape sequences and shell expressions. They are read as data, not sourced. Keep runtime/migration values consistent except for database privileges. The service's environment file must retain the Production/loopback/key-path values above.
5. Copy `deploy.env.example` to `/etc/jajarent/deploy.env`. This operator-owned file uses shell syntax; quote values containing spaces. Configure `/etc/jajarent/pg_service.conf` and mode-0600 `/etc/jajarent/pgpass` for a backup identity. Ensure the backup service targets the same database as the app. Verify an actual restore to a separate database; `pg_restore --list` alone is not a restore rehearsal.
6. Copy `jajarent-api.service.example` to `/etc/systemd/system/jajarent-api.service`, replacing `DEPLOY_ROOT_TO_CONFIRM` with the confirmed directory and verifying the dotnet path. Run `sudo systemctl daemon-reload` and `sudo systemctl enable jajarent-api.service`. The first release creates `current/publish`; do not start the service until that exists.
7. Through `visudo`, grant `jajaadmin` passwordless access to **only** `/usr/bin/systemctl restart jajarent-api.service` (verify `command -v systemctl`). Example sudoers entry: `jajaadmin ALL=(root) NOPASSWD: /usr/bin/systemctl restart jajarent-api.service`. The script uses `sudo -n`; CI cannot respond to a sudo password prompt. Do not grant unrestricted passwordless sudo.
8. Back up the existing API vhost. Replace its placeholder `location /` with the proxy location from `nginx.conf.example`, preserving Certbot's TLS settings and HTTP redirect. Keep port 8080 bound to loopback. Run `sudo nginx -t` before reload. Leave other vhosts unchanged. Configure exact website CORS origins; the loopback proxy is trusted by default.

PostgreSQL connection example for `/etc/jajarent/pg_service.conf` (operator must fill database/role):

```ini
[jajarent_backup]
host=127.0.0.1
port=5432
dbname=DATABASE_TO_CONFIRM
user=BACKUP_ROLE_TO_CONFIRM
```

The corresponding pgpass entry is `host:port:database:user:password`; use the real values only on the server, escape libpq special characters, and keep mode 0600.

## First release and recovery

Run **JajaRent native CI and deployment** manually from `main` with `deploy` selected after configuration. A successful run records `DEPLOY_PATH/current-commit.txt`. Each release keeps `previous-release.txt`. On the first deployment there is no previous application to restore; a failure is reported explicitly and the backup remains.

For a manual application rollback, acquire the same deployment lock, atomically repoint `current` at the recorded previous release, restart `jajarent-api.service`, and verify both readiness endpoints. Retain previous release directories. Only deploy migrations compatible with the prior application if automatic rollback is required. A migration failure can leave earlier migrations applied; review the database before retrying.

Never restore a backup over a live database automatically. Follow [the recovery runbook](README.md) to preserve new writes and the Data Protection key ring. Set `DEPLOY_ENABLED=false` to stop automatic deployment; CI continues.
