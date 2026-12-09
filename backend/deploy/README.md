# Native deployment runbook

Follow [GITHUB_ACTIONS.md](GITHUB_ACTIONS.md) for the verified host inventory, GitHub Secrets, SDK installation, systemd configuration and first release. Production builds and runs directly on the VPS without Docker.

## Release prerequisites

Use the confirmed deployment directory `/var/www/jajarent-api`. Confirm the intended PostgreSQL database and backup role, PostGIS, migration privileges, application environment files, and the existing website/vhost inventory. Review `migrations.sql` against the database before configuring its approved SHA-256. Do not apply an initial migration over existing tables without reconciliation.

Production requires real SMTP/R2 configuration, an approved business policy and a strong random JWT secret. Set explicit website CORS origins and retain TLS for authentication and provider webhooks. Configure KYC, payment and push providers only when enabled. Test provider integrations in sandbox mode before using live credentials.

The runtime and migration environment files and libpq backup service must reference the same database. Protect their credentials outside source control. Keep `/var/lib/jajarent/keys` across releases: losing the key ring prevents decryption of stored addresses and tokens. Back it up with appropriate access controls and encryption.

## Backup and release behavior

The release script builds the exact committed source into an isolated directory while the previous process stays running. It acquires a deployment lock, verifies the SQL hash, takes a custom-format PostgreSQL backup, checks its catalog, migrates/seeds, atomically switches `current`, restarts the dedicated API systemd service, and checks local/public readiness. Both readiness responses must be `Healthy`.

A build, backup or migration failure prevents activation. Failed activation/readiness attempts to restore the previous application release and returns failure. It does not reverse the database schema or remove other website services. Backups and previous releases are retained; plan storage monitoring and retention after a tested recovery policy is established.

After release, verify authorized login, published-property search, admin rejection for non-admins, sandbox payment/webhook processing when enabled, and denial of another user's private documents. Record the commit, migration IDs, health results and timestamp. Monitor failed requests, oldest unprocessed inbox/outbox items and provider failures.

## Recovery

Application rollback restores the prior release symlink and restarts the API while retaining additive schema changes. Keep migrations backward-compatible with the previous application when relying on this mechanism. A first release has no application rollback target.

If database recovery is required, stop writes, retain a fresh forensic backup, restore the pre-release backup to a **new** database and validate it. Switching connection strings requires an explicit reconciliation decision because post-backup writes would otherwise be lost. Preserve the matching Data Protection key ring. Do not automatically run EF Down migrations or overwrite the existing database.

## Current validation limits

The original GitHub build passed all 46 .NET tests and SQL consistency checks. Native deployment failure handling is covered by isolated script tests. Read-only inspection confirmed SSH, the runtime, PostgreSQL and the HTTPS gateway. No application deployment or live provider test has yet been performed. The directory is confirmed as `/var/www/jajarent-api`; its creation, administrative setup and production configuration remain outstanding.
