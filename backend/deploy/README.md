# Native API operations

Use the [server setup guide](GITHUB_ACTIONS.md) to finish the existing VPS installation. The API uses one database, `jajarent_prod`, and its existing `jajarent_prod_user` identity. Runtime and migrations share `/etc/jajarent/api.env`.

## Configuration

`appsettings.json` provides defaults; protected server environment variables provide the production connection string and JWT secret. `Swagger__Enabled=true` enables Swagger in Production. Optional delivery/storage/payment/KYC providers can remain disabled until their credentials are available. Their endpoints remain unavailable where the provider is required.

Keep `/var/lib/jajarent/keys` across application updates. These keys protect stored addresses and tokens. Do not replace them when rebuilding the API.

## Updates and backups

GitHub Actions tests the code, builds on the server and restarts only the API service. It takes a backup of `jajarent_prod` before applying migrations, checks the backup catalog, and requires both loopback and public readiness. Backup catalog validation does not replace a restore rehearsal.

The existing `/etc/jajarent/pg_service.conf` entry named `jajarent_backup` is a **connection label**, not a separate database. It must set `dbname=jajarent_prod` and `user=jajarent_prod_user`; its password remains in the protected pgpass file. A separate backup role or migration database is not required.

## Recovery

If a new application fails readiness, the release script attempts to restore the previous application and reports failure. It retains the database schema and backup. Keep migrations compatible with the previous application when relying on this rollback.

Database restoration is a separate recovery operation. Preserve new writes and the Data Protection key ring before making any restore decision; do not automatically overwrite a live database or run down-migrations.
