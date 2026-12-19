# JajaRent API

.NET 10 modular monolith for the website and mobile app, using one PostgreSQL/PostGIS database. The existing VPS setup uses `jajarent_prod` with `jajarent_prod_user`; see the [server setup guide](deploy/GITHUB_ACTIONS.md). Optional providers can be configured after the API is running.

## Solution

- `JajaRent.Domain`: entities, value objects and lifecycle/payment invariants; no framework or SDK dependencies.
- `JajaRent.Application`: module use cases, validated DTOs, authorization checks and provider/persistence interfaces; depends only on Domain.
- `JajaRent.Infrastructure`: Identity, EF Core, PostgreSQL/PostGIS, Paystack, Dojah, R2, SMTP/SMS, Firebase and durable workers.
- `JajaRent.Api`: versioned HTTP controllers, JWT policies, ProblemDetails, composition, rate limiting, OpenAPI and health.
- `JajaRent.UnitTests` / `JajaRent.IntegrationTests`: domain/provider and real HTTP/PostGIS coverage.

Modules have separate folders/services. The shared `IStore` and DbContext provide a single transactional boundary; module services own business mutations. Controllers never return persistence entities. Internal Admin is never available in public registration.

## Local start with Docker

Install Docker Compose v2 and Python 3. From this directory:

```sh
./scripts/init-dev.sh
docker compose up --build -d
curl --fail http://localhost:8080/health/ready
```

The initializer creates an ignored, mode-0600 `.env` with random development secrets. Compose creates a dedicated local database, runs migrations and role/amenity seeding as a one-shot service, then starts the API. It does not modify another website or database. Do not use this local Compose file for production or point it at an existing data volume without a reviewed migration plan.

Swagger UI: <http://localhost:8080/swagger>. OpenAPI: <http://localhost:8080/swagger/v1/swagger.json>. `GET /health/live` checks the process; `GET /health/ready` requires a reachable database with no pending migrations. Swagger is enabled automatically in Development or explicitly with `Swagger__Enabled=true` in Production. No seed accounts, passwords, property prices or promotion prices are installed.

Dojah's local mock starts a pending session for admin review. Email/SMS tokens go into the private pickup volume, not API responses or application logs. For local verification, inspect those files privately with `docker compose exec api sh`, under `/var/lib/jajarent/pickup`. Never expose pickup files through a web server. R2 uploads and Paystack are unavailable until configured; their absence does not prevent core listing/auth flows.

## Local start with .NET

Install .NET 10 SDK and PostgreSQL with PostGIS. The database user needs extension-creation privileges for the initial migration (the existing production role is used for this VPS setup).

```sh
./scripts/init-dev.sh
# Edit ConnectionStrings__Database in .env for your local database.
dotnet tool restore
dotnet restore JajaRent.slnx --locked-mode
./scripts/run-local.sh --migrate --seed
./scripts/run-local.sh
```

The API does not migrate production databases automatically. For reviewed migrations with environment variables supplied by a secrets manager:

```sh
dotnet ef migrations script --idempotent --project src/JajaRent.Infrastructure --startup-project src/JajaRent.Api --output artifacts/migrations.sql
dotnet run --project src/JajaRent.Api -- --migrate --seed
```

`run-local.sh` parses `.env` as data. Do not source it as a shell script: connection strings contain semicolons. A direct `dotnet run` does not load `.env` by itself.

## Authentication and account verification

1. Register with email, password (at least 12 characters), display name, optional E.164 phone, and one or more of `Tenant`, `Buyer`, `Landlord`, `Seller`, `Agent`.
2. Email/password login is available before email verification, so the user can start verification. Phone/password login requires that the phone has first been verified from an authenticated email session.
3. `auth/verification/start` sends an Identity token through the configured channel. `confirm` verifies it. Password recovery goes to the verified primary email, including when requested using a phone identifier.
4. Access JWTs last 10 minutes by default. Refresh tokens are random 64-byte secrets; only SHA-256 hashes are stored. Refresh rotates once, replay revokes the family, and logout revokes the family. Access JWTs remain usable until expiry after logout; password reset and suspension revoke access immediately through the security stamp.
5. Store refresh tokens in the platform secure store. A website should use a secure BFF/session design rather than browser localStorage. Never put tokens in URLs.

Authentication is limited to 15 requests/minute per IP or authenticated account, contact/verification calls to 20, and overall API traffic to 300. Failed password attempts lock the account after 5 attempts for 15 minutes. Recovery responses do not identify whether an account exists. Only verified, explicitly shared account contact fields are public. These limits are per process; enforce additional distributed/edge limits when scaling horizontally.

To bootstrap an internal admin, register and verify its email first, then run an operator command with `JAJARENT_ADMIN_EMAIL` supplied securely:

```sh
./scripts/run-local.sh --grant-admin
# Docker: docker compose run --rm -e JAJARENT_ADMIN_EMAIL api --grant-admin
```

The command adds the internal role and writes an audit record. It creates no default password.

## API conventions

All product endpoints are under `/api/v1`. JSON enum values use `snake_case` (for example `pending_review`, `monthly`); account role names retain the names above. Query enums accept snake_case or their named equivalents, never numeric values. IDs are UUIDs and timestamps UTC.

`pageNumber` starts at 1; `pageSize` is 1–100. Nearby search requires latitude, longitude and `radiusKm` together; radius is 0.1–100 km. Bounds use `south`, `north`, `west`, `east`; split antimeridian-crossing boxes into two requests. Price filtering/sorting requires a currency to avoid comparing different currencies. Sort values: `newest`, `price_asc`, `price_desc`. `bedrooms` and `bathrooms` are minimums. All listed amenity IDs must match.

PATCH property/profile endpoints accept the complete editable representation; omitted required fields fail validation. Only draft/rejected properties are editable. Published content must not be altered behind an admin's review. To replace a published listing, create a reviewed replacement and close the original until a revision workflow is approved. Closing retains inquiries, messages, payments and audit history.

Exact addresses are private by default. Public responses use a deterministic coordinate rounded to two decimal places. Nearby and bounds searches use that same public point, preventing repeated small search queries from revealing the hidden precise location. The owner can explicitly authorize exact disclosure through `Location.DiscloseExactAddress`; the private coordinate has its own PostGIS geography index. Street addresses and push tokens are encrypted using persisted ASP.NET Data Protection keys. Back up the key ring alongside the database.

Endpoint groups:

| Group | Coverage |
|---|---|
| `app/config`, `home`, `property-types`, `amenities`, `locations/suggestions` | Startup, browse and lookup data |
| `auth/*`, `me` | Registration, email/phone login, rotation, logout, recovery, verification and profile |
| `properties`, `properties/featured`, `properties/{id}` | Published-only filters, nearby/bounds, details and contact |
| `me/favorites`, property `inquiries` / `reports` | Buyer/tenant engagement |
| `advertiser/dashboard`, `advertiser/properties/*` | Owner-bound drafts, submission, closing, photos and documents |
| `me/enquiries`, `advertiser/enquiries`, `conversations/*` | REST messages and recipient read state |
| `kyc/sessions`, `kyc/status`, `kyc/webhooks/dojah` | Hosted KYC sessions and signed results |
| `me/notifications`, `me/devices` | Durable in-app notifications and optional FCM devices |
| `promotions/packages`, checkout, `payments/*`, `webhooks/paystack` | Priced packages, verified fulfillment and durable inbox |
| `admin/*` | Property/KYC/document review, reports, packages, payments and user suspension |
| `property-documents/{id}/download-url` | Owner/admin-only private download |

The generated OpenAPI document is the route/schema inventory. Bearer requirements and admin/advertiser policies appear per operation. No admin mobile app or separate mobile database is created. SignalR is optional and not enabled; REST remains authoritative.

## Cloudflare R2

Configure `R2__Endpoint` as the account S3 API endpoint, access/secret keys, a private bucket, a separate image bucket and an HTTPS public media domain attached only to the image bucket. Give the server bucket-scoped object permissions. Keep the private bucket's public access disabled. Configure CORS to allow PUT from approved client origins and the `Content-Type` header.

1. The authenticated owner requests an upload intent specifying content type and exact byte size. Allowed photos: JPEG/PNG/WebP, up to 10 MiB; private documents: PDF/JPEG/PNG, up to 20 MiB.
2. The app PUTs bytes to the returned URL with the specified Content-Type within 5 minutes. URLs target the R2 S3 endpoint, not the public media domain.
3. Complete with `uploadId`, sort order and alt text. The API verifies intent ownership, property, prefix, expiry, existence, size and MIME metadata. It never accepts arbitrary storage keys or client URLs.
4. The API copies the object to an immutable final key in the private bucket using an ETag precondition, so reuse of the PUT URL cannot replace a completed image. Images have a unique property/sort-order constraint; reorder is transactional.
5. On approval, the outbox copies reviewed photos to the public image bucket. URLs can briefly return 404 until that job completes; monitor the outbox. Private documents never get copied there. Owners/admins receive signed GET URLs valid for 3 minutes.

Add a private-bucket lifecycle rule expiring `staging/` objects after a short operational retention period. Final orphan cleanup and document retention need an approved retention policy. MIME metadata validation is implemented; an external malware/content-inspection provider is not configured. Set `X-Content-Type-Options: nosniff` on public media delivery and do not permit SVG/HTML uploads.

## Paystack sandbox

Enable `Product__PaymentsEnabled` only after configuring the API key, webhook signing secret and approved HTTPS callback URL. Create promotion packages through the admin API with approved prices in **minor currency units** and durations. No Figma sample prices are seeded. Rental and basic listings are free; checkout purchases only an explicit featured/premium package for a published sale listing.

Send a unique `Idempotency-Key` header for each purchase. The server snapshots amount, currency, duration, kind and purchaser email. Reusing a key for another purchase returns 409. The reference is saved before initialization; after an ambiguous timeout, inspect/verify that reference before creating another purchase. A pending payment with no checkout URL may require provider reconciliation; do not automatically charge again.

Register `/api/v1/webhooks/paystack`. Modern `Paystack-Signature` validation checks HMAC-SHA512 over timestamp + raw body, constant-time equality and a 5-minute freshness window. Legacy `x-paystack-signature` is opt-in and never used to bypass an invalid modern signature. Webhooks enter an idempotent durable inbox; a worker calls Paystack's verify API. Only a successful reference/amount/currency/customer-email match activates one promotion. The client callback is never proof of payment. A closed listing is never republished by a late payment.

Test with Paystack test-mode keys and an HTTPS tunnel, including abandoned payments, timeouts, duplicate signed events and mismatched transaction details. No real provider transactions were performed in this workspace.

## Dojah and SMS

Production `Dojah__Mode=Dojah` requires App ID, widget public key, published widget ID and the **subscription webhook secret**. `POST kyc/sessions` returns public widget configuration and a server-created reference (not an invented session-creation endpoint). Supply that reference when launching the mobile/web widget. Subscribe the `kyc_widget` service to `/api/v1/kyc/webhooks/dojah`.

The backend validates HMAC-SHA256 over the exact body, binds the reference and widget ID, and stores only status/reference metadata and a receipt digest. `Completed` alone does not pass KYC. Top-level success plus every configured `Dojah__RequiredChecks` must pass. Until the required checks are approved/configured, completed sessions enter `needs_review`. Client callbacks cannot change KYC status. No NIN, BVN, selfies, raw responses or document links are retained.

`Product__KycRequiredRoles` and `Product__OwnershipDocumentsRequired` are independent controls. Browsing never requires advertiser KYC. Configure the required roles and ownership checks to match the product policy; they do not globally block API startup. Dojah KYC never substitutes for ownership-document review.

`Delivery__Mode=Disabled` leaves email delivery unavailable while allowing API startup. Configuring `Delivery__Mode=Smtp` enables email delivery with STARTTLS. Optional Dojah SMS uses the documented messaging endpoint; configure the Dojah secret key, registered sender ID and `Delivery__SmsEnabled=true`. Development pickup and mock KYC are explicitly rejected in production.

## Optional push notifications

REST in-app notifications work without a push provider. The replaceable Firebase adapter is disabled by default. To enable it, configure `Push__Enabled=true`, `Push__ProjectId`, Firebase application default credentials (workload identity or a mounted service-account credential outside the repo), and each mobile platform in Firebase. Device registration expects the current Firebase installation ID in the `installationId` request field.

The durable outbox creates in-app notifications exactly once within the database transaction. Push sends generic notification text plus a stable `deliveryId`, kind and target ID; clients fetch content through the authenticated REST API and deduplicate by delivery ID. Push is at-least-once, retries after a lease expires, and removes provider-confirmed unregistered devices. Monitor `Notification.PushAttempts/NextPushAt`, inbox attempts and oldest pending outbox age. External delivery cannot be transactionally atomic with PostgreSQL.

## Tests and release

```sh
# Dedicated local/CI test PostgreSQL server; never a production database.
export JAJARENT_TEST_DATABASE='Host=localhost;Port=5432;Username=test_user;Password=...;Database=postgres'
./scripts/test.sh
```

Tests create and drop only randomly named `jajarent_test_<uuid>` databases. PostGIS must be installed; the test role needs CREATEDB and extension privileges. Integration tests use real Identity, JWT, migrations, PostGIS and HTTP controllers, with deterministic provider adapters. See [delivery status](../docs/delivery-status.md) for measured results and external-service limits. Production uses native .NET deployment through GitHub Actions; the Docker files above are optional local-development tooling.

For deployment, follow [deploy/README.md](deploy/README.md). No actual VPS target was established, so nothing has been deployed.

## GitHub-hosted builds and deployment

Use the [GitHub Actions setup guide](deploy/GITHUB_ACTIONS.md) to build/test on GitHub and transfer the tested source over SSH and build/publish it natively on the server. Your laptop does not need the .NET 10 SDK for that workflow. Production deployment stays disabled until the server and GitHub environment are configured.

## Startup organization

`Program.cs` is the composition root. `Hosting/ApplicationConfiguration` binds and validates configuration; persistence, identity, application services, provider clients, API conventions and HTTP security each have a separate registration module. `RequestPipeline` preserves middleware order. `MaintenanceCommands` owns migrate/seed/admin commands, and `DatabaseHealth` owns readiness.

`appsettings.json` contains shared non-secret defaults, including connection-string placeholders, optional provider sections, request limits, CORS and proxy settings. `/etc/jajarent/api.env` continues to override these on the VPS. Never commit production credentials. This refactor does not change routes, authentication rules or database migrations.

## Property inspections

An advertiser may include `inspection` in a property create or edit request, e.g. `{"fee":5000,"currency":"NGN","rules":"Meet at reception."}`. Property responses expose `inspectionAvailable`. Existing listings default to unavailable.

Tenants and buyers submit a future time (ISO 8601 with offset, to the minute) to `POST /api/v1/properties/{id}/inspections` with an `Idempotency-Key` header. The booking holds that property and start time and snapshots the terms. The owner has up to 24 hours to accept or decline via `POST /api/v1/advertiser/inspections/{id}/accept` or `/decline`. Participants see requests under `me/inspections` and `advertiser/inspections`. Requests cannot be cancelled manually.

Acceptance confirms a free inspection immediately. For a paid inspection the requester has up to one hour to call `POST /api/v1/me/inspections/{id}/checkout` and pay through Paystack. Both deadlines end by the scheduled visit. Checkout requires a verified email and enabled payments. Signed charge notifications are verified by the existing payment worker. The agent and requester receive in-app notifications on confirmation. Payments verified after expiry enter payment review for manual reconciliation. Refunds require a separate policy.

### Private single-bucket R2 storage

`R2:UseSignedImageUrls` defaults to `true`. Set `Endpoint` to the account S3 endpoint (without a bucket path), `PrivateBucket` to your bucket, and supply `AccessKey` and `SecretKey` through protected production configuration. Keep public bucket access disabled. `ImageBucket` and `PublicMediaDomain` are unused in this mode. No database migration is required.

Published listing image URLs expire after `R2:ImageUrlMinutes` (default 15, allowed 1–60). Clients should fetch the listing again to obtain fresh URLs instead of persisting image URLs. API response shapes are unchanged. Approval leaves photos in the private bucket; finalized uploads remain immutable. Document downloads still require the owner or an admin and expire after three minutes. Signed URLs grant access to anyone holding the URL until expiry.

Existing two-bucket installations can retain their public image domain by explicitly setting `UseSignedImageUrls=false`. For browser uploads, configure bucket CORS for the frontend origin and PUT with Content-Type; CORS does not grant public object access.
