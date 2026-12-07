# DSP — Digital Services Platform

Government e-services platform: a .NET 10 **modular monolith** (Clean Architecture modules with their own schemas, outbox and inbox; 3 host processes), SQL Server, RabbitMQ (Rebus), Elsa 3 workflows, orchestrated with .NET Aspire; React + AEGOV portal and shadcn back office.

* Architecture: [docs/architecture.md](docs/architecture.md)
* API contract: [docs/api-contract.md](docs/api-contract.md)
* Design/feature reference: [docs/reference/moet-portal-analysis.md](docs/reference/moet-portal-analysis.md)

## Prerequisites

.NET SDK 10, Docker Desktop, Node.js 22+, Python 3 (smoke test only).

## Run everything

```bash
cd src/Web && npm install && cd ../..          # once, for the portal and back office
dotnet run --project src/Aspire/Dsp.AppHost   # opens the Aspire dashboard
```

| What | URL |
|---|---|
| Aspire dashboard (logs, traces, metrics) | printed on start (http://localhost:15180) |
| Gateway / APIs | http://localhost:8080 |
| Citizen portal | http://localhost:5273 |
| Back office | http://localhost:5274 |
| Mailpit (emails), RabbitMQ management | links in the dashboard |
| API reference (per service, Development) | `<service>/scalar` |

First start pulls the SQL Server, RabbitMQ, SeaweedFS and Mailpit images. Each service migrates its own database and the Catalog seeds three sample services.

## End-to-end check

```bash
python scripts/smoke_test.py
```

Submits an application, pays, has an officer return it for correction, resubmits, approves, and checks search, permissions and notifications, using **development tokens** from `POST http://localhost:8080/dev/token` (Development only):

```bash
curl -s -X POST localhost:8080/dev/token -H "content-type: application/json" \
  -d '{"kind":"staff","roles":["officer"],"permissions":["tasks.view","tasks.work","applications.view"]}'
```

## Sign-in with the real identity providers

* **Citizens** — IdentityServer `https://idstaging.moec.gov.ae`: register a public client for the portal (redirect `http://localhost:5273/auth/callback`) and an API scope (placeholder `dsp-api`).
* **Staff** — AD FS: register an OIDC application for the back office (redirect `http://localhost:5274/auth/callback`), issue `upn` and group claims, and set the bootstrap admins in the Access service (`Access:BootstrapAdmins`).
* Configure authorities/audiences in `src/Aspire/Dsp.AppHost/appsettings.json` (`Dsp:Auth`) and the apps' `.env` files.

## Tests

```bash
dotnet test Dsp.slnx        # domain tests + architecture (layering) tests
```

## Repository layout

```
src/Aspire        AppHost (orchestration) and ServiceDefaults (telemetry, health, resilience)
src/Platform      shared kernel, application/infrastructure/web building blocks, integration contracts
src/Hosts         Delivery and Platform hosts (compose modules into one process each); Workflow runs from its Api project
src/Services      modules: Catalog, Applications, Workflow, Payments, Documents, Notifications, Access, Localization, Content — each Domain/Application/Infrastructure/Api
src/Gateway       YARP API gateway
src/Web           npm workspace: apps/portal, apps/backoffice, packages/ui, packages/shared
tests             domain tests per service, architecture tests
docs              architecture, API contract, reference analysis
```
