# JajaRent

Shared backend for the website and mobile app: [backend/README.md](backend/README.md).

The original logo in `library-read-oc8jqi_k/` is preserved. This workspace contained no existing website, backend, source project documents, Git metadata, or deployment configuration. The new solution lives entirely in `backend/`.

See [architecture decisions](docs/architecture-decisions.md), [delivery status](docs/delivery-status.md), and [deployment runbook](backend/deploy/README.md).

GitHub repository: [arhziz/Jajarentapi](https://github.com/arhziz/Jajarentapi).

[GitHub Actions deployment setup](backend/deploy/GITHUB_ACTIONS.md) runs .NET 10 builds and tests in GitHub; no local SDK is required for CI/CD.
