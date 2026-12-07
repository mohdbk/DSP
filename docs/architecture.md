# DSP — Digital Services Platform: Architecture

A government e-services platform: citizens discover services and apply online; each service runs as a configurable
workflow; officers work applications from a task inbox; administrators manage the catalogue and back-office access.

## 1. Principles

| Principle | How it shows up |
|---|---|
| **Modular monolith: modules are the unit of design, hosts the unit of deployment** | Each module (Catalog, Applications, Workflow…) owns its code, **database schema**, migrations, outbox and inbox; nobody reads another module's tables. Modules are composed into 3 host processes (see §3); any module can be moved to its own host (its Api project runs it alone) without code changes. Architecture tests enforce the boundaries. |
| **Clean Architecture in every service** | `Domain → Application → Infrastructure → Api`, enforced by architecture tests (`tests/Dsp.ArchitectureTests`). |
| **Async by default** | Modules integrate through events/commands on RabbitMQ (**Rebus**, MIT) with a platform-owned **transactional outbox + inbox** per module (`{schema}.DspOutbox` / `DspInbox`). Module code depends only on `IEventBus` / `IIntegrationEventHandler<T>`, never on the bus library. The only synchronous call is Applications → Catalog (read published service). |
| **Configurable services** | A service is a **versioned JSON document** (content + JSON Schema form + workflow id). Its process is an **Elsa 3 workflow**. New services need no code. |
| **Bilingual, accessible** | Every citizen-facing string is `{ en, ar }`; UIs use AEGOV (UAE Design System) + React Aria, RTL-first. |
| **Zero-trust between edge and services** | The gateway forwards bearer tokens; **every service validates tokens and enforces authorization itself**. |
| **Open-source licences only** | MIT/Apache-2.0 components (Rebus, Elsa 3, React Flow, NJsonSchema, SeaweedFS, YARP, Gotenberg, QRCoder…). MediatR and MassTransit v9 (commercial) and MinIO (no longer open) deliberately avoided. |

## 2. System context

```
 Citizens ──► Portal (React)  ─┐                         ┌─► IdentityServer (idstaging.moec.gov.ae)  ◄─ UAE PASS / local accounts
                               ├─► Gateway (YARP) ──► services
 Staff ────► Back office (React)┘                         └─► AD FS (OIDC)  ◄─ Active Directory
```

## 3. Modules and hosts

| Host process | Database | Modules | Why together / apart |
|---|---|---|---|
| **Delivery** (`src/Hosts/Dsp.Delivery.Host`) | `dsp_delivery` | Catalog, Applications, Documents, Payments, Registry | The citizen journey; highest traffic, scaled out as one unit |
| **Platform** (`src/Hosts/Dsp.Platform.Host`) | `dsp_platform` | Localization, Access, Content, Reference, Notifications | Supporting capabilities every portal and module reads |
| **Workflow** (`Dsp.Workflow.Api`) | `dsp_workflows` | Workflow (Elsa engine + task inbox) | Background engine with its own load, scaling and failure profile |

Each host is one ASP.NET application with one container; modules plug in with `Add{Module}Module()` / `Start{Module}ModuleAsync()`. Shared ports that are per module (`IUnitOfWork`, `IEventBus`) are keyed by module and injected by convention (`ModuleServices`); multi-module hosts forbid the unkeyed ones. Modules find each other by module name (`https+http://catalog`), mapped by the AppHost to whichever host runs them, so moving a module changes only the AppHost.

Messaging (`Dsp.Platform.Infrastructure/Messaging`): one RabbitMQ queue per module (its own copy of every event), 5 delivery attempts then `{module}-error`, inbox de-duplication by message id, and a per-instance auto-delete queue per host for `AccessChanged` (instant permission revocation).

### Modules

| Service | Owns | Exposes | Consumes |
|---|---|---|---|
| **Catalog** | Topics, services, immutable service-document versions + current-value projection, known Studio processes | Public catalogue, admin (drafts/publish, workflow options) | `ProcessPublished`, `ProcessDeactivated` |
| **Applications** | Applications (JSON data + revisions + search index), status history | Citizen apply/track/correct/cancel, back-office search | `SetApplicationStatus`, `ApplicationWorkflowStarted`, `PaymentRequested`, `PaymentCompleted` |
| **Workflow** | Service Studio processes (versions), Elsa workflow definitions/instances, human tasks | Task inbox, Elsa API (for the Service Studio) | `ApplicationSubmitted/Resubmitted/Cancelled`, `PaymentCompleted`, `HumanTaskCompleted` |
| **Payments** | Payments | Pay (mock gateway locally) | `RequestApplicationPayment` |
| **Documents** | Document metadata (bytes in S3 storage), application-ownership projection | Upload/list/download | `ApplicationSubmitted` |
| **Notifications** | Notifications (in-app inbox; email/SMS delivery), database-managed notification types (icon, tone, channels) | Citizen inbox, notification types (public + admin) | `ApplicationSubmitted`, `ApplicationStatusChanged`, `SendNotification` |
| **Registry** | Organisations (representatives, authorised services, versioned profiles), item types, registry items (licences, branches, certificates…) with history | Citizen organisations/items, applicant-context check, back-office registry admin | `IssueRegistryItem`, `RenewRegistryItem`, `AmendRegistryItem`, `ChangeRegistryItemStatus`, `NotifyOrganizationRepresentatives` (publishes `RegistryItemIssued/Changed`, `SendNotification`) |
| **Reference** | Shared lists of values (legal forms, sectors, emirates…) with labels, order, hierarchy and external codes | Public lists for forms, back-office list editor, external-code mapping | — (publishes `ReferenceListChanged`) |
| **Access** | Roles, role→permission mappings, role assignments to AD users/groups | `/me`, roles & assignments admin | — (publishes `AccessChanged`) |
| **Localization** | Languages, UI text, notification templates (database-managed) | Public languages/resources, translation admin | — (publishes `LanguagesChanged`, `TranslationsChanged`) |
| **Content** | Portal hero carousel slides and media (bytes in S3 bucket `dsp-content`) | Public slides + Range-streamed media, slide/media admin | — (publishes `HeroSlidesChanged`) |
| **Gateway** | — | Single entry point, rate limiting, security headers, dev tokens (Development only) | — |

### End-to-end flow (default workflow `dsp-default-approval`)

```
Portal ─POST /applications─► Applications ──ApplicationSubmitted──► Workflow (Elsa)
                                   ▲                                   │ fee > 0?
                                   │◄──SetApplicationStatus(PendingPayment)
             Payments ◄──RequestApplicationPayment──────────────────────┤
                │──PaymentRequested──► Applications (Pay action shown)  │ wait for payment (bookmark)
 Citizen pays ─►│──PaymentCompleted──► Applications, Workflow ──────────┤
                                   │◄──SetApplicationStatus(UnderReview)│
                                                                         │ HumanTask(queue "officer")
 Officer (inbox) ─complete(Approve | Reject | ReturnForCorrection)──────►│ resume bookmark
                                   │◄──SetApplicationStatus(Approved…)──┘
 Notifications ◄── ApplicationSubmitted / ApplicationStatusChanged  (in-app + email)
```

## 4. Clean Architecture inside a module

```
Dsp.<Service>.Domain          Aggregates, value objects, domain events, invariants. References only Dsp.Platform.Domain.
Dsp.<Service>.Application     Use cases (ICommand/IQuery handlers), ports (repositories, gateways), DTOs,
                              domain-event → integration-event translation. No EF/Rebus/ASP.NET/Elsa.
Dsp.<Service>.Infrastructure  EF Core (SQL Server), integration-event handlers (thin adapters → commands), HTTP clients,
                              S3, SMTP, Elsa, NJsonSchema — implementations of the ports.
Dsp.<Service>.Api             Minimal-API endpoint modules + composition root.
```

Shared code lives in `src/Platform`:

| Library | Contents |
|---|---|
| `Dsp.Platform.Domain` | `Entity`, `AggregateRoot`, `IDomainEvent`, `Result`/`Error`, `SearchNormalizer` (Arabic-aware) |
| `Dsp.Platform.Application` | `ICommand/IQuery` + handlers (no MediatR), `IDomainEventHandler`, ports: `IUnitOfWork`, `IEventBus`, `ICurrentUser`, `IAccessResolver` |
| `Dsp.Platform.Infrastructure` | `DspDbContext` (dispatches domain events, then commits entities + outbox atomically), outbox dispatcher + inbox, Rebus wiring, SQL Server, JSON columns |
| `Dsp.Platform.Web` | Multi-issuer JWT auth, permission policies, ProblemDetails, endpoint modules, OpenAPI/Scalar |
| `Dsp.Contracts` | Integration events/commands and the **permission catalogue** — the only code services share |

## 4a. Lists

All listings go through one mechanism. `ListRequest` holds the search text, sort, paging, filters, ranges and facets.
A module's `ListSpec<T>` declares the allowed fields as LINQ expressions, and the platform's `IListExecutor` runs it:
in SQL for EF Core sources, in memory for small composed lists, always with the same validation and response shape
(`ListPage<T>`). Endpoints bind the query string with a `ListQuery` parameter. The web apps share one URL-state hook
(`useServerList`), the back office renders lists with a single `DataTable`, and the portal uses AEGOV list controls.

## 5. Data design

### Services: versioned JSON documents + current-value projection (Catalog)
* `ServiceVersions` — append-only history of the full JSON document (`Draft → Published → Retired`, `ISJSON` check).
* `Services` — one row per service with a **projection of the current published version** (names, topic, audiences, fee summary, flags, normalised search text) for fast listing/search.
* Applications **pin** the version (and copy its form schema/UI schema/document groups) at submission.

### Applications: JSON data + revisions + derived search index
* `Applications.Data` — the submitted JSON (validated against the version's JSON Schema draft-07 with NJsonSchema; the portal validates the same schema with AJV).
* `ApplicationDataRevisions` — every version of the data (audit trail: what exactly was submitted when).
* `ApplicationSearchIndex` — **every leaf value** flattened to `(Path, normalised Value, Number, Date)`, rebuilt on each data change. Enables back-office free-text and per-field search on any field without declaring it. Fields can opt out with `"x-dsp-searchable": false`. This is the one place an EAV shape is used — as a rebuildable projection, never as the source of truth.
* Projection columns (status, applicant, service, dates, payment) serve queues and dashboards.

### Registry: one generic model instead of a table per domain
* `Organizations` + `Representatives` + `OrganizationVersions` — every profile change is a new version; applications and
  items record the version they were made for, so later changes never rewrite history.
* `ItemTypes` (database-managed: numbering, validity, who may hold, optional parent type) and `Items` (holder, status,
  validity, JSON data, optional parent item) with `ItemHistory` (each change with the data right after it). A new kind of
  licence or registration is configuration, not a migration.
* Applications call the Registry with the **citizen's own token** (forwarded by `UserCredentialsHandler`) so the Registry's
  representation rules decide who may apply for which organisation and item.

Why not EAV as storage: no schema validation, painful versioning/audit, pivot-heavy queries, N rows per read/write. JSON + projections gives standard validation, cheap versioning and fast targeted queries.

## 6. Identity & authorization

| Audience | Authentication | Authorization |
|---|---|---|
| Citizens | IdentityServer (`https://idstaging.moec.gov.ae`), Authorization Code + PKCE; UAE PASS / local accounts federated there | Ownership checks (citizens only see their own data; others' IDs return 404) |
| Staff | **AD FS** (OIDC) | **Permission-based**: permissions fixed in code (`Dsp.Contracts.Access.Permissions`); roles created at runtime in the Access service and mapped to permissions; roles assigned to AD users or AD groups |

* Services accept both issuers: a policy scheme reads the token's `iss` and forwards to the matching JWT scheme.
* Endpoints declare `RequirePermission("applications.view")`. Services resolve the caller's permissions from Access (`GET /api/access/me` with the caller's own token) and cache them 60 s.
* Human tasks are routed by **queue = role code**; "available" tasks are those whose queue is one of the officer's roles.
* Development only: the gateway mints signed dev tokens (`POST /dev/token`) accepted when `Auth:DevTokens:Enabled` and the environment is Development.

## 7. Workflows (Elsa 3)

* Each service document names a workflow definition (`application.workflow.definitionId`); default `dsp-default-approval`.
* DSP activities: **Set application status**, **Request payment**, **Wait for payment**, **Human task** (bilingual title, queue, outcomes → designer ports, SLA), **Wait for resubmission**, **Send notification**.
* Activities publish commands through the platform outbox; bookmarks are resumed by `PaymentCompleted`, `ApplicationResubmitted` and `HumanTaskCompleted` (completing a task commits it and the event atomically, so a resume is never lost).
* **Processes** ([process-format.md](process-format.md)): the Service Studio edits DSP's own process format (a validated graph of status, payment, task, wait, notification and condition steps). On publish it is compiled into an Elsa flowchart of the DSP activities and published as a new Elsa version (`IProcessDeployer`). Elsa is the runtime only; replacing it means rewriting the compiler, not the Studio or saved processes.
* Elsa's REST API is exposed at `/api/workflow/elsa/*` behind `workflows.*` permissions (read-only inspection of definitions and instances).

## 8. Frontends

`src/Web` npm workspace: `apps/portal` (citizens), `apps/backoffice` (staff; includes the **Service Studio** at `/studio`: process list, flow diagram with automatic layout, step inspector, live validation, publish/version history), `packages/ui` (React Aria components styled with AEGOV + Tailwind; JSON-Schema form renderer on RJSF), `packages/shared` (API client, OIDC, i18n/RTL). Visual and feature reference: `docs/reference/moet-portal-analysis.md`.

## 9. Running locally

`dotnet run --project src/Aspire/Dsp.AppHost` starts SQL Server (7 databases), RabbitMQ, SeaweedFS (S3), Gotenberg (HTML → PDF for certificates; JavaScript off, no network), Mailpit, all services, the gateway (`http://localhost:8080`), the portal (`:5273`) and back office (`:5274`), with the Aspire dashboard for logs, traces and metrics. `python scripts/smoke_test.py` exercises the full workflow end to end.

## 10. Production notes / roadmap

* **Deployment**: `aspire publish` → Docker Compose or Kubernetes manifests; per-service SQL logins with least privilege; secrets in a vault.
* **Migrations**: services auto-migrate in Development only; production runs EF migration bundles in the pipeline.
* **Elsa at scale**: configure distributed locking + distributed runtime before running >1 Workflow replica.
* **Seed media** (`deploy/seed-media`, hero videos/posters) should be tracked with Git LFS; in production serve `/api/content/media` through a CDN (responses are immutable and content-addressed).
* **Malware scanning**: every upload (citizens' documents, staff media) is streamed to ClamAV (clamd `INSTREAM` over TCP, `IMalwareScanner` in the platform) before anything is stored. Only a clean verdict passes: an infected file is refused with one neutral message (`Upload.Malware`), and when the scanner is unreachable, times out or the file is over its limit, the upload is refused with 503 (`Upload.ScanUnavailable`). Configure `Dsp:ClamAv` (`Host`, `Port`, `TimeoutSeconds`, `MaxStreamBytes`, default 210 MB) or the `clamav` connection string; without either, Development accepts files with a warning and every other environment refuses uploads. Locally, `Dsp:ClamAv:Enabled=true` starts the `clamav/clamav` container with `src/Aspire/Dsp.AppHost/clamav/clamd.conf` (stream limit above the 200 MB video limit; limits exceeded are reported as infected).
* **Security backlog**: SMS gateway, real payment gateway adapter (redirect + webhook), BFF pattern for the SPAs if tokens in the browser are not acceptable, OpenSearch for cross-service search.
* **Permissions freshness**: cached 60 s per service as a safety net; every instance consumes `AccessChanged` on its own temporary queue and clears its cache at once, so revocations apply on the next request.
