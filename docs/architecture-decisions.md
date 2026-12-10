# Architecture decisions

## 1. Repository inspection and source precedence

On 2026-12-04 the workspace contained only the supplied JajaRent logo. No AGENTS.md, website/backend sources, Git metadata, deployment configuration, project scope document or realtor schema document was present. The user subsequently instructed: “create a new directory.” `backend/` contains the new solution and the original image is unchanged. The detailed attached request is the implementation baseline. Reconciliation with the two source documents remains pending; no claim is made to have reviewed unavailable files.

## 2. One modular monolith for all clients

The six requested projects form one deployable API with one PostgreSQL database and a `jajarent` schema, including an isolated EF migration-history table. There is no mobile-only backend. Identity, Profiles, Listings/Search, Media, Engagement, KYC, Promotions, Notifications and Admin have separate use-case services/controllers; shared persistence enables atomic cross-module transactions. Domain and Application have no EF, ASP.NET, HTTP client or storage SDK references. Infrastructure owns those details. No existing website code was available to integrate; the admin HTTP contract is ready for the website.

## 3. Payments scope conflict

The earlier design excludes payments, while the later mobile scope explicitly approves paid promotion. Implement only sale-listing featured/premium promotion, with free rental/basic sale listings. No rent collection, deposits, escrow or property-purchase payment is introduced. Packages are admin-managed data and no prices are seeded. Test prices are isolated test fixtures. A purchase snapshots package terms. Backend Paystack verification and a unique payment-to-promotion constraint protect fulfillment; the client cannot activate a promotion.

## 4. Roles scope conflict

Replace the coarse owner/client taxonomy with multi-role Tenant, Buyer, Landlord, Seller and Agent. Property owner is a relationship, not another public authorization role. Internal Admin is assigned only by an audited operator command. An advertiser role never grants access to another user's listings. Suspensions and password resets invalidate security stamps; refresh token families are separately revocable.

## 5. Account verification and KYC are different

Registration requires an email, with an optional E.164 phone. Email/password bootstraps account verification; verified phone/password supports the requested login UX. Recovery uses verified primary email. Email/phone verification does not imply advertiser KYC. Advertiser KYC does not imply ownership. Business must approve which advertiser roles/checks/documents are required; the configured rules apply independently of whether optional providers are enabled. A Dojah result without an approved required-check policy goes to human review.

## 6. Privacy and public search

Exact private address text is encrypted; precise location is a private WGS84 geography point. Public map/search use a deterministic point rounded to two decimal places until explicit owner disclosure. Using that same public point for filters prevents triangulation through radius/bounds queries. Two GIST indexes support precise/internal and approximate/public geography. Display area metadata comes from the reviewed listing. Public property DTOs exclude owner-private review notes and sensitive contact fields.

## 7. Listing lifecycle and editing

Draft/rejected listings can be edited and submitted. Only admins can publish or reject pending submissions. Owners may close a listing without deletion, including cancelling an unpublished listing. Published edits are rejected to prevent bypassing review; a future revision workflow is an unresolved product decision. Closing preserves all inquiry, payment, message and audit records. A valid point is required on submission, not draft creation. PATCH uses a complete editable DTO, documented in OpenAPI.

## 8. Storage trust boundary

Clients receive short-lived PUT permission only for server-generated private staging keys. Completion verifies the persisted intent and R2 object metadata, then conditionally copies to a new key so a still-valid PUT URL cannot mutate accepted content. Approval publishes photos via the outbox. Ownership documents remain private and independently reviewed. Provider interface keeps object storage replaceable. Cleanup/retention and external malware scanning require an operational policy/provider before rollout.

## 9. Transactions, concurrency and notification delivery

Multi-row writes use EF transactions. PostgreSQL transaction-scoped advisory locks serialize refresh families, favorites, checkout idempotency keys, upload ordering and payment fulfillment. Database unique constraints are the final safeguard. Entity version tokens detect other concurrent writes. Provider webhooks are signature-checked and idempotently recorded. Paystack processing is leased/retried. In-app notifications use a transactional outbox; failures defer individual events rather than block the whole queue. Optional FCM delivery is at-least-once with stable delivery IDs for client deduplication. REST remains the source of truth; SignalR is not required.

## 10. Provider documentation checked

Provider-specific behavior was checked against official documentation on 2026-12-04:

- [Paystack transactions](https://paystack.com/docs/api/transaction/) and [webhook verification](https://paystack.com/docs/payments/webhooks/).
- [Dojah widget launch](https://docs.dojah.io/api-reference/hosted-flows-easyonboard/launch-a-flow), [signed webhooks](https://docs.dojah.io/api-reference/core-concepts/webhooks-signatures.md), [verification result semantics](https://docs.dojah.io/api-reference/hosted-flows-easyonboard/flow-results-webhooks), and [SMS](https://docs.dojah.io/api-reference/messaging/send-sms.md).
- [R2 presigned URLs](https://developers.cloudflare.com/r2/api/s3/presigned-urls/) and [S3 configuration](https://developers.cloudflare.com/r2/get-started/s3/).
- [Firebase Admin setup](https://firebase.google.com/docs/admin/setup) and [message delivery](https://firebase.google.com/docs/cloud-messaging/send/admin-sdk).

No undocumented Dojah session endpoint is invented. Webhook secrets remain server-side; only widget public configuration is returned. Paystack supports the current timestamped signing-secret format and explicitly opt-in legacy signatures.

## 11. Operations and deployment

Use .NET 10 with pinned, locked NuGet dependencies, PostGIS migrations, structured JSON logging, health checks, request limits, explicit CORS origins and explicitly configurable production Swagger. Production has no development authentication/KYC shortcut. Data Protection keys must persist and be backed up; infrastructure must encrypt/protect that key volume. Secrets are environment/secret-manager inputs and excluded from source/build contexts.

On 2026-12-09, the user selected native server builds without Docker and supplied `jajaadmin@104.207.66.64` with `api.jajarent.com`. Read-only SSH verified Ubuntu 24.04, PostgreSQL 16, .NET 10 runtime and an HTTPS Nginx gateway. GitHub Actions tests the source, then transfers the committed backend for a server-side SDK build, backup, reviewed migration and systemd rollout. The confirmed deployment directory is `/var/www/jajarent-api`. Directory creation, SDK installation, service permissions and production configuration remain to be completed; no application deployment is claimed. See the [native deployment guide](../backend/deploy/GITHUB_ACTIONS.md).

On 2026-12-10, server setup was reduced to the existing `jajarent_prod` database and `jajarent_prod_user` identity, with a single `api.env` for runtime and migrations. Disabled external providers no longer block startup. The API was built, migrated and verified on loopback in Production with Swagger enabled. The one-time administrator script installed systemd and connected the existing Nginx vhost; public HTTPS readiness and Swagger subsequently passed.
