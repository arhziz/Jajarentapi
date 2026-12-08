# Deployment runbook

No deployment was attempted: this new workspace supplies neither a verified VPS target nor working deployment credentials. Do not infer that `api.jajarent.com` is the target.

## Required inputs

- Actual API DNS name, Ubuntu VPS address and approved SSH identity/operator access.
- Existing website process, vhost, listening ports, release directory and database inventory, so they can be preserved.
- Production PostgreSQL connection through a secrets manager; a distinct migration account with PostGIS/schema privileges and a least-privilege runtime account. `CREATE EXTENSION postgis` may require the database operator.
- Current backup location, tested restore access, approved maintenance window and previous immutable image reference.
- TLS certificate and explicit website CORS origins; confirm reverse-proxy IPs (`ReverseProxy__KnownProxies__0` etc.). Never trust arbitrary forwarded headers.
- Random JWT secret, persisted Data Protection key directory owned by container UID 1654, with access controls and encrypted backup.
- Approved KYC roles/checks, ownership-review policy, property-type catalog, supported currencies and approved promotion packages/prices/durations.
- R2 account endpoint, bucket-scoped credentials, private/image buckets, image public domain and CORS.
- Paystack environment-specific API/webhook secrets and HTTPS callback; Dojah App ID/public key/widget/subscription webhook secret and SMS secret/sender ID if enabled.
- SMTP configuration; optional Firebase project/platform configuration and application default credentials for push.

## Prepare and review

1. Inventory the actual host and website before changing anything. Keep the API in a separate directory, service and vhost. Port 8080 in the example is a configurable placeholder; first verify it is unused.
2. Build/test the exact source, export/review `deploy/migrations.sql`, and publish an immutable Docker tag/digest. Keep the previous image. Review each pending migration against a copy of the existing database. Do not apply an initial migration over pre-existing tables with the same names without reconciliation.
3. Create `/etc/jajarent/api.env` from the documented variables, with mode 0600. Use Production environment, the actual AllowedHosts/CORS values, `Product__PolicyConfirmed=true` after approval, SMTP, and real R2 configuration. Development mock/pickup are rejected. Do not include secrets in image layers or shell command arguments.
4. Create `/var/lib/jajarent/keys`, writable only by the app UID/group. Data Protection keys decrypt stored addresses/tokens; losing them loses access to those values. Keep the key ring across releases and protect it at rest.
5. Install a **separate** Nginx API vhost from the example. Retain all website vhosts. Validate with `nginx -t` before reload. TLS terminates at Nginx. The container publishes only to loopback. Explicitly configure the Docker bridge proxy address if necessary; default ASP.NET forwarding trust is loopback only.
6. Configure provider webhooks and storage CORS. Run sandbox smoke tests before live-mode keys. Leave paid promotions disabled until packages/prices are approved.

## Backup and release

GitHub Actions now builds/tests the API, publishes a digest-pinned image and can deploy it over SSH. Follow [GITHUB_ACTIONS.md](GITHUB_ACTIONS.md) for the exact environment secrets, variables and server configuration. Deployment is disabled until configured.

`release.sh` runs inside a release directory on the verified VPS. It requires `JAJARENT_IMAGE`, `DEPLOY_ROOT` and `EXPECTED_MIGRATIONS_SHA256` from the deployment job, plus the protected `/etc/jajarent/deploy.env` server configuration. It discovers the previous running API image, locks deployments, verifies the reviewed SQL hash, backs up the configured database, validates the backup catalog, then runs the migration service and rolls out only the API. Both loopback and public HTTPS readiness must pass and the running container must use the requested digest. A failed rollout attempts image rollback while retaining the schema and backup.

The backup service and application connection strings must identify the same database. Backup catalog validation does not replace a restore rehearsal. No `docker compose down -v`, database drop, or website replacement is performed.

After release, verify liveness/readiness, authorized login, a published-property search, admin rejection for non-admins, a sandbox transaction/webhook, and a private-document denial to another user. Record the deployed image digest, migration IDs, health results and timestamp. Monitor oldest unprocessed inbox/outbox age, attempts, 5xx rates and provider failures. The implementation has no live deployment record yet.

## Rollback

If the new application is unhealthy, set `JAJARENT_IMAGE` back to the recorded previous image and run `docker compose -f compose.production.yaml up -d --no-deps api`, then verify readiness. Retain additive schema changes so data written by the new version survives. Do not automatically run EF Down migrations on production.

If a migration needs database restoration, stop writes, preserve a fresh forensic backup, restore the pre-release backup to a **new** database and validate it. Switching connection strings requires an explicit data-reconciliation decision because post-backup writes would otherwise be lost. Preserve the matching Data Protection key ring. Do not overwrite the existing database or website without an approved recovery plan.

## Final infrastructure checks

The local machine had no Docker daemon, so the Dockerfile/Compose image execution remains to be checked by CI or the VPS staging environment. Integration tests did run against a temporary native PostgreSQL/PostGIS instance. No production secrets, SMTP/R2/Dojah/Paystack/FCM credentials were available; test adapters are not live provider smoke tests.
