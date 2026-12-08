# GitHub Actions setup for Jajarentapi

Repository: https://github.com/arhziz/Jajarentapi

Your laptop does not need .NET 10 or Docker to use this workflow. GitHub-hosted runners install the SDK, start PostGIS, build and test the solution, and build the container.

## What runs

- Pull requests targeting `main`: build, tests, migration SQL consistency, deployment-script tests, and Docker build. No production secrets or publishing jobs are used.
- Pushes to `main`: the same checks, followed by publication of a multi-architecture image to `ghcr.io/arhziz/jajarentapi:sha-<commit>`.
- The release image is deployed by immutable digest, not by a mutable `latest` tag.
- Automatic production deployment runs only when repository variable `DEPLOY_ENABLED` is exactly `true`.
- A manual run from `main` with the `deploy` checkbox selected can perform the first deployment after configuration.

Official actions are pinned to commit hashes. Deployments cannot cancel one another mid-migration; the server also takes a deployment lock. Database backups happen before migrations. A failed rollout attempts to restore the previous API image and keeps the database/backup; no database down-migration or website deletion is performed.

## Configure GitHub

Create an environment named **production** under Settings → Environments. Restrict its deployment branch to `main`; configure required reviewers if your release process calls for them.

Add these **production environment secrets**:

| Secret | Value |
|---|---|
| `SSH_HOST` | Verified server IPv4 address or DNS hostname |
| `SSH_USER` | Dedicated SSH deployment username |
| `SSH_PRIVATE_KEY` | Private deployment key; its public key belongs in that user's authorized_keys |
| `SSH_KNOWN_HOSTS` | Verified OpenSSH known_hosts entry for the server, including `[host]:port` for a nondefault port |

Verify the SSH host key using the server console or another trusted channel. The workflow does not disable host-key checks or trust an unverified key fetched during deployment. Do not paste a private key in chat or commit it.

Add these **production environment variables**:

| Variable | Value |
|---|---|
| `SSH_PORT` | SSH port; defaults to `22` |
| `DEPLOY_PATH` | Dedicated deployment root, for example `/opt/jajarent-api`; absolute, no spaces/dots/trailing slash |
| `APPROVED_MIGRATIONS_SHA256` | SHA-256 of the reviewed `backend/deploy/migrations.sql` |

The build summary displays the SQL hash, and the `deployment-review-<commit>` artifact contains the SQL. Review it against the existing database before setting the hash. Unchanged schemas can deploy automatically; a changed migration script must be reviewed and its approved hash updated. This protects the existing database while allowing ordinary application updates.

Keep **repository variable** `DEPLOY_ENABLED` unset or `false` until the first deployment is configured and verified. Set it to `true` to enable deployment on future successful pushes to `main`. It must be a repository variable because job eligibility is evaluated before environment variables are loaded.

The built-in `GITHUB_TOKEN` publishes the image with job-scoped `packages: write`. No personal access token is committed or needed for Actions publishing. GitHub container packages have their own visibility; a public source repository does not guarantee a public image. For private packages, preconfigure the server's Docker login with a read-only `read:packages` credential. Alternatively, deliberately make the package public. Workflow logs display only the image digest, never registry credentials.

## Prepare the Ubuntu server

Do this after confirming the actual host, current website configuration and database. No target is assumed in the repository.

1. Install Docker Engine/Compose v2, `curl`, `flock`, and PostgreSQL client tools compatible with the production database. The server does not need .NET 10 because the runtime is in the container.
2. Create the dedicated deployment directory, owned by the deployment user, and a protected backup directory outside the repository. Docker access is privileged; grant it only to this deployment operator.
3. Install protected runtime configuration at `/etc/jajarent/api.env` using the settings in the backend README. Set Production, real database/provider settings, approved business policy, JWT secret and AllowedHosts. Include the loopback health hostname in AllowedHosts as well as the actual API hostname.
4. Install `/etc/jajarent/migration.env` with the same application configuration but a migration-capable database identity if runtime permissions are restricted. Both identities must point to the same intended database. Preinstall PostGIS if only the database operator can create extensions.
5. Install `deploy.env.example` as `/etc/jajarent/deploy.env`, replace placeholders, and protect it from untrusted writes. This file uses shell syntax and references the configuration/credential files; it contains no API keys. Its `DEPLOY_CONFIG` override is intended for controlled tests only.
6. Configure `/etc/jajarent/pg_service.conf` and a mode-0600 `/etc/jajarent/pgpass` for a backup role. The `PGSERVICE` database must match the runtime/migration database. Verify a real restore to a separate database before production deployment.
7. Create `/var/lib/jajarent/keys`, writable by container UID 1654, and protect/back up that key ring. Preserve it between deployments. Set up encryption for the key directory/backup at the infrastructure level.
8. Configure read-only GHCR access if the image is private. Confirm `docker pull ghcr.io/arhziz/jajarentapi@sha256:<published-digest>` works without exposing the credential.
9. Add the separate Nginx API vhost and TLS certificate from the deployment runbook. Preserve the existing website. Confirm the selected loopback port is unused and set `API_PORT`, `LOCAL_HEALTH_URL`, `API_ORIGIN`, CORS and trusted proxy settings consistently.

Application secrets stay on the server; GitHub receives only SSH access secrets. The workflow transfers three files—Compose, release script and reviewed SQL—to `DEPLOY_PATH/releases/<commit>-<run>-<attempt>`. It does not upload `.env`, private keys or database dumps.

## First deployment and rollback

After a successful build/publish, inspect the migration artifact, configure production secrets/variables and server files, then run **JajaRent CI and deployment** from the Actions tab on `main`, selecting `deploy`.

The script records the previous image, takes and validates a database backup, pulls the tested image, migrates/seeds, updates only the `jajarent-api` Compose service, and checks both loopback and HTTPS readiness plus the running image digest. `DEPLOY_PATH/current-image.txt` is written only after success.

If rollout fails, an existing API image is restored and readiness checked. The job still fails so the release is not reported as successful. A first release has no prior image to restore. Additive schema changes remain; restoring a database backup requires the explicit recovery/data-reconciliation process in [README.md](README.md). An image rollback uses the current release's Compose configuration; review configuration-changing releases and retain older release directories for manual recovery.

To stop automatic deployment, set repository variable `DEPLOY_ENABLED=false`. CI and image publication continue. The workflow and local script tests can be prepared without server credentials, but an actual deployment cannot be verified until those details are supplied.

Reference: [GitHub's official container publishing guide](https://docs.github.com/en/actions/tutorials/publish-packages/publish-docker-images).
