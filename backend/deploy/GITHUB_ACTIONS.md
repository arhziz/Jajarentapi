# JajaRent server setup

The API uses the existing VPS and **one database**:

| Setting | Value |
|---|---|
| Server | `jajaadmin@104.207.66.64` |
| API directory | `/var/www/jajarent-api` |
| Database / role | `jajarent_prod` / `jajarent_prod_user` |
| Application settings | `/etc/jajarent/api.env` |
| Service | `jajarent-api.service` |
| Internal listener | `http://127.0.0.1:8080` |
| Swagger | `https://api.jajarent.com/swagger/index.html` |

Nginx, HTTPS, PostgreSQL/PostGIS and the .NET 10 SDK are already installed. The API has been published, the existing database backed up and migrated, and loopback readiness/Swagger checks passed. Systemd and Nginx are installed; public HTTPS readiness and Swagger checks passed on 2026-12-10.

## Finish the one-time installation

From the Mac's Terminal, run:

```bash
ssh -t -i ~/.ssh/jajarent_admin jajaadmin@104.207.66.64 \
  'sudo bash /var/www/jajarent-api/current/backend/deploy/install-service.sh'
```

Enter the server sudo password in Terminal. The script installs and starts the API service, backs up and updates only the existing API Nginx vhost, retains its certificate/HTTP redirect, validates Nginx, and checks public readiness and Swagger. It also corrects the existing backup connection to `jajarent_prod` and permits GitHub Actions to restart only this API service.

The API and migration command both read `/etc/jajarent/api.env`. A separate migration environment file or database is not required. `appsettings.json` contains normal defaults and the `ConnectionStrings:Database` setting; the server's `ConnectionStrings__Database` environment variable supplies the private production value. Keep passwords out of the public repository.

Swagger is enabled explicitly with `Swagger__Enabled=true` while the application remains in Production. Email, KYC, payments, push and object storage may remain disabled/unconfigured for this initial setup. Their features are unavailable until configured; disabled providers do not prevent the API from starting. Development pickup/mock providers remain prohibited in Production.

## Subsequent GitHub builds

The **production** environment and SSH secrets are already configured. The workflow tests the API before deploying. To deploy manually, select **JajaRent native CI and deployment → Run workflow → deploy** on `main`.

Existing secrets: `SSH_HOST`, `SSH_USER`, `SSH_PRIVATE_KEY`, `SSH_KEY_PASSPHRASE`, `SSH_KNOWN_HOSTS`.

Existing environment variables: `DEPLOY_PATH=/var/www/jajarent-api`, `SSH_PORT=22`, and `APPROVED_MIGRATIONS_SHA256`. The SQL hash remains `f6ce89c2cd16636f96a4d5bb6e1b932e808ccf1e14a3605f7aef1e85caba7392`. Update it when reviewed migration SQL changes.

Optional repository variable `DEPLOY_ENABLED=true` enables deployment after successful pushes to `main`. Leave it unset for manual deployments. `/etc/jajarent/deploy.env` is optional; built-in defaults match this VPS.

Each update builds on the server, backs up the **same** database using the existing libpq connection files, migrates using `api.env`, restarts the API, and verifies readiness. Failed readiness restores the previous application where available. No additional production database is created. Integration-test databases exist only in the isolated GitHub CI PostgreSQL service.

## Check the running API

```bash
systemctl status jajarent-api --no-pager
curl -fsS https://api.jajarent.com/health/ready
curl -fsS https://api.jajarent.com/swagger/v1/swagger.json
```

The readiness response must be `Healthy`. For service errors, use `sudo journalctl -u jajarent-api -n 60 --no-pager`. See [the recovery notes](README.md) if an application update fails.
