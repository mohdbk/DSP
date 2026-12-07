# DSP API contract (v1)

All APIs are reached through the **gateway** (`/api/...`). JSON is camelCase; enums are strings. Errors are RFC 7807 `ProblemDetails` (`title`, `detail`, `status`, `code`, `traceId`, and `errors` for validation; **validation keys for application data are JSON-Pointer-like paths without the leading slash, e.g. `studentNumber`, `guardian/phone`, `siblings/0/name`**).

**Multi-language.** Localised text is always a map of language code → text, written `L` below, e.g. `{ "ar": "…", "en": "…" }`; more languages appear as more keys (`"ur"`, `"fr"`…). The enabled/required/default languages are managed in the database by the **Localization** service (§8) — never hard-code `en`/`ar`. Every *required* language must be present in published content; clients pick `l[current] ?? l[default] ?? first`.

**Auth**
- Citizens: bearer token from IdentityServer (`https://idstaging.moec.gov.ae`, scope `dsp-api`).
- Staff: bearer token from AD FS. Every back-office endpoint requires a **permission** (listed per endpoint); permissions come from roles assigned in the Access service.
- Anonymous endpoints are marked *(public)*.

---

## 0. Lists — one contract for every listing

Every endpoint that returns a list, from the inbox to a dropdown's options, works the same way and is backed by
the server:

| Query parameter | Meaning |
|---|---|
| `q` | Free-text search (each list decides which fields; the catalogue adds synonyms and spacing variants) |
| `sort` | Comma-separated fields, `-` for descending: `sort=-dueAt,referenceNumber` |
| `page`, `pageSize` | 1-based page; size 1–100 (default 20) |
| `f.<field>=<value>` | Filter; repeat the parameter (or comma-separate) for several values of one field (OR); different fields AND |
| `f.<field>.from` / `f.<field>.to` | Inclusive range (ISO dates, a bare date covers the whole day; or numbers) |
| `facets=<field>,…` | Counts per value; each facet ignores its own filter so the other values stay selectable |

Response: `{ items, page, pageSize, totalCount, facets?: { <field>: [{ value, count }] } }`. Unknown sort, filter or
facet fields are refused with 400, and the message lists the allowed ones (`errors["sort"]`, `errors["f.<field>"]`).

Localized names (`L`) sort in the reader's language: the apps send `Accept-Language` with the UI language on every call
(first language taken, e.g. `ar`), falling back to English where a name lacks that language. Names that are only
stored as JSON in SQL tables (an application's service or applicant name) are not sortable.

Each list declares its fields in a `ListSpec` (Application layer). Large lists run in SQL; small ones are built in
memory on the server with the same rules. The fields are listed in each module's `*Lists` class. Only
`/api/localization/languages` (the language settings document) and command results such as `/tasks/bulk` are not
lists.

## 1. Catalog — services as versioned JSON documents

A service has an immutable history of **versions** (`Draft → Published → Retired`). At most one draft and one published version exist at a time. The public API always returns the **current published** version; applications pin the version they were submitted under.

### 1.1 Service document (the JSON stored per version)

```jsonc
{
  "code": "CERT-EQUIVALENCY",              // unique, immutable after first publish
  "slug": "certificate-equivalency",       // unique, URL key
  "name": L, "summary": L, "description": L,
  "topic": "certificates",                 // topic slug
  "audiences": ["individuals"],            // individuals | businesses | government
  "serviceType": "procedural",             // procedural | informational | inquiry
  "applicantTypes": ["chartered-accountants", "local-accounting-firms"], // codes of the "applicant-types" reference list; checked on save
  "eligibleApplicants": L,                  // optional: conditions the types cannot express
  "processingTime": { "value": 5, "unit": "workingDays", "note": L },   // unit: instant | minutes | hours | workingDays | days
  "fees": {
    "summary": { "type": "fixed", "amount": 150, "currency": "AED" },  // type: none | fixed | from
    "groups": [ { "title": L, "items": [ { "label": L, "amount": 150 } ] } ],
    "fines":  [ { "text": L, "amounts": [500] } ]
  },
  "channels": ["website", "smart-app"],     // codes of the "application-channels" reference list; checked on save
  "availability": L,
  "requirements": [ L ],
  "documentGroups": [
    { "title": L, "condition": L | null,
      "documents": [ { "code": "PASSPORT", "name": L, "mandatory": true, "subItems": [ L ] } ] }
  ],
  "steps": [ { "actor": "applicant", "text": L } ],                    // actor: applicant | entity
  "outputs": [ L ], "legalBasis": [ L ], "termsAndConditions": L,
  "faqs": [ { "question": L, "answer": L } ],
  "relatedServices": ["transcript"],                                    // slugs
  "sdgs": [4],
  "contact": { "phone": "800...", "email": "..." },
  "isMostRequested": true,
  "icon": "certificate",
  "searchKeywords": { "en": ["equivalency"], "ar": ["معادلة"] },
  "application": {
    "mode": "internal",                    // internal (DSP form + workflow) | external
    "externalUrl": null,
    "requiresLogin": true,
    "form": {
      "schema":   { /* JSON Schema draft-07 for the application data */ },
      "uiSchema": { /* RJSF ui schema; bilingual via "ui:title": L, "ui:description": L, "ui:enumNames": {"en": [...], "ar": [...]} */ }
    },
    "workflow": { "definitionId": "dsp-default-approval" },            // Elsa workflow definition; omitted → platform default
    "rules": [                                                          // terms checked before submission (optional, ≤ 20)
      { "conditions": [ { "field": "renewal/years", "operator": "greaterThanOrEqual", "value": "2" } ],  // 1–10
        "match": "all",                                                 // all (default) | any
        "message": { "en": "Renewals must be for at least 2 years.", "ar": "يجب أن تكون مدة التجديد سنتين على الأقل." } }
    ]
  }
}
```

`application.rules` are the service's terms: each rule's conditions (form field paths, the same operators and
comparisons as process conditions) must hold, otherwise the applicant sees its message beside the fields it tests.
The portal checks them before review; Applications checks them again at submission and resubmission with the version
the application was submitted under. Saving checks that every field exists in the form, every message is complete in
the required languages, and values are given where the operator needs one.

Every leaf of `application.form.schema` is searchable by staff unless the property has `"x-dsp-searchable": false`.

### 1.2 Public endpoints *(public)*

| Method | Path | Response |
|---|---|---|
| GET | `/api/catalog/topics` | `Topic[]` — `{ slug, name: L, icon, order, serviceCount }` |
| GET | `/api/catalog/services?topic=&audience=&q=` | `ServiceSummary[]` |
| GET | `/api/catalog/services/{idOrSlug}` | `PublishedService` |

```ts
type ServiceSummary = { id: string; code: string; slug: string; version: number; name: L; summary: L;
  topic: { slug: string; name: L }; audiences: string[]; feeSummary: { type: "none"|"fixed"|"from"; amount?: number; currency: string };
  processingTime?: { value?: number; unit: string; note?: L }; channels: string[]; isMostRequested: boolean; icon?: string;
  applicationMode: "internal"|"external"; updatedAt: string };
type PublishedService = { id: string; version: number; publishedAt: string; isActive: boolean; document: ServiceDocument };
```
`q` matches every text field of the published document in both languages (Arabic-normalised).

### 1.3 Back-office endpoints

| Method | Path | Permission | Body → Response |
|---|---|---|---|
| GET | `/api/catalog/admin/services` | `catalog.view` | → `AdminServiceSummary[]` `{ id, code, slug, name: L, topic, isActive, publishedVersion?, draftVersion?, updatedAt, updatedBy }` |
| POST | `/api/catalog/admin/services` | `catalog.edit` | `{ document }` → 201 `AdminService` (creates v1 draft) |
| GET | `/api/catalog/admin/services/{id}` | `catalog.view` | → `AdminService` |
| PUT | `/api/catalog/admin/services/{id}/draft` | `catalog.edit` | `{ document }` → `AdminService` (creates the draft from the published version if none) |
| DELETE | `/api/catalog/admin/services/{id}/draft` | `catalog.edit` | → 204 |
| POST | `/api/catalog/admin/services/{id}/draft/publish` | `catalog.publish` | → `AdminService`; 400 `Catalog.WorkflowUnavailable` (path `application/workflow/definitionId`) when an internal service names a workflow that is not a platform workflow or an active published process |
| GET | `/api/catalog/admin/services/{id}/versions/{version}` | `catalog.view` | → `ServiceVersion` |
| POST | `/api/catalog/admin/services/{id}/activate` · `/deactivate` | `catalog.publish` | → 204 (activate checks the workflow like publish) |
| GET | `/api/catalog/admin/workflows` | `catalog.view` | → `{ id, name: L, description?: L, kind: Platform\|Process, isActive, publishedVersion? }[]` — platform workflows, then Service Studio processes (the Catalog's copy, kept from `ProcessPublished` / `ProcessDeactivated`) |
| GET/POST | `/api/catalog/admin/topics` · PUT `/{slug}` | `catalog.view` / `catalog.edit` | `{ slug, name: L, icon, order }` |

```ts
type ServiceVersion = { version: number; state: "Draft"|"Published"|"Retired"; document: ServiceDocument;
  createdAt: string; createdBy: string; publishedAt?: string; publishedBy?: string };
type AdminService = { id: string; code: string; slug: string; isActive: boolean;
  published?: ServiceVersion; draft?: ServiceVersion; versions: Omit<ServiceVersion, "document">[] };
```
Validation errors on documents use paths like `name/ar`, `application/form/schema`.

---

## 2. Applications — JSON data documents

Statuses: `Submitted`, `PendingPayment`, `UnderReview`, `ReturnedForCorrection`, `Approved`, `Rejected`, `Cancelled`. Statuses after submission are set by the service's **workflow**. Payment status: `NotRequired | Pending | Paid`.

### 2.1 Citizen

| Method | Path | Body → Response |
|---|---|---|
| POST | `/api/applications` | `{ serviceId, data: object, organizationId?, registryItemId? }` → 201 `{ id, referenceNumber, status }` — `data` is validated against the published version's `form.schema`. With `organizationId` the citizen applies on behalf of an organisation they may act for **for this service**; with `registryItemId` the application is about an item they (or that organisation) hold. Both are checked with the Registry using the citizen's own token (400 with the reason when not allowed). Unmet terms (`application.rules`) → 400 with `code: "Applications.RulesNotMet"`, `failedRules: [index…]` (into the rules, for the message in the reader's language) and `errors` keyed by field path |
| GET | `/api/applications/mine` | → `ApplicationSummary[]` |
| GET | `/api/applications/{id}` | → `ApplicationDetail` |
| PUT | `/api/applications/{id}/data` | `{ data }` → 204 — only while `ReturnedForCorrection`; resubmits and resumes the workflow. The terms of the version it was submitted under apply (400 `Applications.RulesNotMet` as above); `ApplicationDetail.form.rules` carries them |
| POST | `/api/applications/{id}/cancel` | → 204 — only before a decision |

**Applications made for an organisation** are shared with its representatives: `/mine` lists them for every current
representative, and the detail is visible to all of them (`submittedBy` names who applied). Correcting, paying, cancelling
and uploading documents need authorisation for that service (`canManage` on the detail; otherwise 403, or 404 for a
payment). Access follows current representation: someone removed from the organisation loses it, even if they submitted
the application. Documents and Payments apply the same rule (through `IOrganizationAccess`, which asks the Registry with the
citizen's own token).

```ts
type ApplicationSummary = { id: string; referenceNumber: string; serviceId: string; serviceName: L; status: Status;
  paymentStatus: PaymentStatus; amountDue?: number; currency: string; actionRequired?: ActionRequired; submittedAt: string; updatedAt: string;
  statusName?: L };   // the process's own name for the status (applicant's name in the portal, officers' in the back office)
type ActionRequired = { type: "Pay" | "Correct"; note?: string;
  reasons?: { code: string; label: L }[]; fields?: string[] };   // Correct: officer's reasons; parts to correct (empty = whole form)
type ApplicationDetail = ApplicationSummary & {
  serviceVersion: number; data: object;
  form: { schema: object; uiSchema: object };              // snapshot of the version applied under
  documentGroups: ServiceDocument["documentGroups"];        // snapshot
  paymentId?: string;
  onBehalfOf?: { organizationId: string; version: number; name: L };   // summary carries onBehalfOf?: L (the name)
  subjectItem?: { itemId: string; number: string; typeCode: string };
  history: { status: Status; at: string; note?: string; reasons?: { code: string; label: L }[]; statusName?: L }[];
  applicantStatusName?: L };   // back office only: what the applicant sees for the current status
```

### 2.2 Back office

| Method | Path | Permission | Response |
|---|---|---|---|
| GET | `/api/backoffice/dashboard` | `dashboard.view` | `{ countsByStatus: Record<Status, number>, submittedToday, awaitingReview }` |
| GET | `/api/backoffice/applications?status=&serviceId=&q=&field.{path}={value}&sort=newest\|oldest&page=1&pageSize=20` | `applications.view` | `{ items: { id, referenceNumber, serviceId, serviceName: L, status, paymentStatus, fee, currency, applicantName: L, applicantEmiratesId?, submittedAt, updatedAt }[], page, pageSize, totalCount }` |
| GET | `/api/backoffice/applications/{id}` | `applications.view` | `ApplicationDetail & { applicant: { userId, name: L, emiratesId?, email? }, workflowInstanceId?, history: {..., changedBy}[] }` |

`q` searches reference number, applicant name/Emirates ID **and every searchable value in the application data**. `field.{path}` filters on one data field (e.g. `field.studentNumber=12345`).

---

## 3. Workflow — Elsa 3 engine + human task inbox

Every submitted application starts the Elsa workflow named in its service version (`application.workflow.definitionId`, default `dsp-default-approval`: payment if a fee is due → officer review → decision). Workflows use DSP activities: **Set application status**, **Request payment**, **Wait for payment**, **Human task**, **Wait for resubmission**, **Send notification**.

### 3.1 Task inbox (back office)

| Method | Path | Permission | Body → Response |
|---|---|---|---|
| GET | `/api/workflow/tasks?scope=mine\|available\|all&status=Open&applicationId=&page=&pageSize=` | `tasks.view` | `{ items: HumanTask[], page, pageSize, totalCount }` |
| GET | `/api/workflow/tasks/{id}` | `tasks.view` | `HumanTask` |
| POST | `/api/workflow/tasks/{id}/claim` · `/release` | `tasks.work` | → 204 |
| POST | `/api/workflow/tasks/{id}/complete` | `tasks.work` | `{ outcome: string, note?: string, reasons?: string[], correctionFields?: string[] }` → 204. `reasons` are item codes of the outcome's `reasonList` (active items only); `correctionFields` only when the outcome has `selectFields` |
| POST | `/api/workflow/tasks/{id}/assign` | `tasks.reassign` | `{ userId, userName?, names?: L }` → 204 (`names`, per language from the staff directory, wins over `userName`) |

```ts
type HumanTask = { id: string; title: L; instructions?: L; applicationId: string; referenceNumber: string; serviceName: L;
  queue: string;                     // role code whose members may work the task
  status: "Open"|"Claimed"|"Completed"|"Cancelled"; assigneeId?: string; assigneeName?: string;
  outcomes: { code: string; label: L; requiresNote: boolean; style: "primary"|"secondary"|"danger"; reasonList?: string; reasonsRequired?: boolean; selectFields?: boolean }[];
  outcome?: string; note?: string; reasons?: { code: string; label: L }[]; correctionFields?: string[];
  createdAt: string; dueAt?: string; completedAt?: string };
```
`available` = open tasks whose `queue` is one of the caller's role codes. Only the assignee can complete a claimed task.

### 3.2 Service Studio processes

A process is DSP's own workflow format ([process-format.md](process-format.md)). Drafts may be incomplete and are saved with their validation issues; publishing compiles a draft without errors into Elsa and records the engine version. The process `id` is the `workflow.definitionId` that services reference; it never changes.

| Method | Path | Permission | Body → Response |
|---|---|---|---|
| GET | `/api/workflow/processes` | `workflows.view` | `ProcessSummary[]` = `{ id, name: L, description?: L, isActive, publishedVersion?, publishedAt?, draftVersion?, updatedAt, updatedBy }` |
| GET | `/api/workflow/processes/designer-metadata` | `workflows.view` | `{ format, stepTypes, statuses, finalStatuses, facts: { code, kind, name: L, operators }[], outcomeStyles, requiredLanguages, maxSteps, maxOutcomes }` |
| POST | `/api/workflow/processes/validate` | `workflows.design` | `{ definition }` → `{ issues: Issue[], isValid }` (nothing saved) |
| POST | `/api/workflow/processes` | `workflows.design` | `{ definition }` → 201 `Process` |
| GET | `/api/workflow/processes/{id}` | `workflows.view` | `Process` = `{ summary, versions: { version, state: Draft\|Published\|Retired, engineVersion?, createdAt, createdBy, publishedAt?, publishedBy? }[], draft?, published?, draftIssues: Issue[] }` |
| PUT · DELETE | `/api/workflow/processes/{id}/draft` | `workflows.design` | `{ definition }` → `Process` · discard the draft → `Process` |
| POST | `/api/workflow/processes/{id}/draft/publish` | `workflows.publish` | → `Process`; 400 with `errors` keyed `steps.<stepId>.<field>` when the draft has errors |
| POST | `/api/workflow/processes/{id}/deactivate` · `/activate` | `workflows.publish` | → `Process` (deactivated: new applications cannot start it; running ones continue) |
| GET | `/api/workflow/processes/{id}/versions/{version}` | `workflows.view` | version with its `definition` |

`Issue` = `{ severity: Error|Warning, code, message, stepId?, field? }`. Integration events: `ProcessPublished { processId, version, name, publishedAt }`, `ProcessDeactivated { processId, deactivatedAt }`.

Elsa's own REST API stays at `/api/workflow/elsa/*` (read-only inspection; generated definitions are marked read-only).

---

## 3a. Registry — organisations, representatives and registry items

A generic registry: **organisations** under citizen accounts (with representatives and versioned profiles) and **registry
items** of database-managed **item types** — licences, branches, trademarks, certificates, agency registrations… Items are
issued and changed by service workflows (`registry` steps, §3.2 / process-format.md) and by staff.

### 3a.1 Citizen (`/api/registry/me`)

| Method | Path | Body → Response |
|---|---|---|
| GET / POST | `/organizations` | → `OrganizationSummary[]` / `{ tradeLicenseNumber, issuingAuthority, name: L, legalForm?, activities? }` → 201 `Organization` (the citizen becomes the main owner; status `PendingVerification`; 409 for a duplicate licence) |
| GET | `/organizations/{id}` | → `Organization` (404 unless the citizen represents it) |
| PUT | `/organizations/{id}/profile` | `{ name, legalForm?, activities? }` → `Organization` (new profile version) — needs *manage others* |
| POST / DELETE | `/entities/{id}/representatives[/{repId}]` | `{ emiratesId: "784-YYYY-NNNNNNN-C", name: L, roleCode, canManageOthers, allowedCategories?: string[], validUntil? }` → `Entity` (403 without *manage others*; the owner cannot be removed). The person is recognised by Emirates ID when they sign in with UAE PASS. |
| POST | `/entities/{id}/transfer-ownership` | `{ emiratesId, name?: L, previousOwnerRole?: string \| null }` → `Entity`. Owner only (403 `Registry.NotOwner`). A current representative is promoted, anyone else is added as owner. The previous owner keeps `previousOwnerRole` (not an owner role), or leaves when it is null. `Entity.isOwner` tells the portal whether to offer it. |
| GET | `/organizations/{id}/can-act?service=` | → `{ allowed, organizationId, version, name, reason? }` |
| GET | `/applicant-context?organizationId&service&itemId` | → `{ allowed, reason?, organizationId?, organizationVersion?, organizationName?, itemId?, itemNumber?, itemTypeCode? }` — used by Applications at submission |
| GET | `/items`, `/items/{id}` | → items held by the citizen or by organisations they represent; detail adds `data`, `history[]`, `parentItemId`, `children[]`. Both carry `verificationCode`, which the holder shares. |

**Public verification** (anonymous, rate-limited at the gateway): `GET /api/registry/verify/{code}` →
`{ number, typeName: L, holderName: L, issuedAt, expiresAt?, status, statusSince?, parentNumber? }`, or 404
`Registry.RecordNotFound`. The code is 12 characters (dashes, spaces and case are ignored). A record number is never
accepted: numbers are sequential and could be used to list holders. The portal's `/verify/{code}` tries the certificate
endpoint first, then this one. `status` is the status as it stands now: an active record past its expiry counts as `Expired`.

### 3a.1b Entity registration (reviewed, from the profile)

An entity type may name a **registration service** (`registrationServiceCode`). That service is a *hidden* catalogue
service (`"visibility": "hidden"`, `application.registry.registersEntities: true`): it never appears in catalogue
lists, search or topic counts, but loads by id or slug. Citizens start it from **My entities → Register**. The portal
builds the form from the entity type and submits a normal application:

```jsonc
{ "entity": { "typeCode": "organization", "identifiers": { "tradeLicenseNumber": "…", "issuingAuthority": "…" },
              "name": { "en": "…", "ar": "…" }, "profile": { … } },
  "representative": { "roleCode": "authorized-signatory", "validUntil": "2027-09-30T00:00:00Z", "allowedServices": [] },
  "termsAccepted": true }
```

At submission (and resubmission), Applications calls `POST /api/registry/me/entity-registrations/check`
`{ serviceCode, data }` with the citizen's token. That checks the identifiers (format and duplicates), the profile
against the type's schema, the chosen role (`canSelfRegister`) and the authorisation end (`maxAuthorizationMonths`),
and refuses with field errors before any officer sees the request. The service's workflow ends with a
`registerEntity` registry step. Direct `POST /me/entities` is refused (409) for types with a registration service.
Documents such as the authorisation letter come from the hidden service's document groups.

### 3a.1c Categories, lookups and conditional profiles

- **Permissions by service category.** A representative's `allowedCategories` are catalogue topic slugs (e.g.
  `trademarks`); empty means all categories. "Can act for a service" checks the service's category, looked up in the
  catalogue and cached. A service the catalogue does not know matches no category, and unknown categories are refused.
- **Lookup connectors** (`/api/registry/admin/connectors[/{code}]`, `registry.types.manage`) are configured in the
  database:
  - a URL template whose `{identifierKey}` placeholders are filled (escaped) from the entity's identifiers;
  - headers, where a value `{secret:Config:Key}` is read from configuration and never stored;
  - a timeout;
  - `namePaths` (language to dot path) and a `profileMapping` (profile field to dot path).

  An entity type names its `lookupConnectorCode`; citizens call `POST /api/registry/me/entity-types/{code}/lookup`
  `{ identifiers }` and get `{ available, found, name, profile, message }`. A 404 means not found; errors and timeouts
  mean unavailable, and the citizen fills the form in themselves. Development seeds `licensing-dev`, backed by a mock
  endpoint.
- **Conditional profile and form fields** use JSON Schema `if`/`then`/`else`. They are enforced on the server for both
  entity profiles and application forms, by the shared `JsonSchemaValidator` (JsonSchema.Net), which replaced
  NJsonSchema because NJsonSchema silently ignored conditionals.

### 3a.2 Back office (`/api/registry/admin`)

| Method | Path | Permission |
|---|---|---|
| GET | `/organizations?q&status&page&pageSize`, `/organizations/{id}` | `registry.view` |
| POST | `/organizations/{id}/verify` `{ nerId }`, `/suspend`, `/reactivate`, `/close` | `registry.manage` |
| GET | `/items?type&status&q&page&pageSize`, `/items/{id}` | `registry.view` |
| POST | `/items/{id}/status` `{ status: Suspended\|Active\|Revoked\|Cancelled, note? }` | `registry.manage` |
| GET / PUT | `/item-types`, `/item-types/{code}` `{ name, description?, numberPrefix, validityMonths?, maxTermMonths?, holders: Person\|Organization\|Any, isActive, parentTypeCode? }` | `registry.view` / `registry.types.manage` |

Numbers are `PREFIX-YYYY-NNNNNN`, per type and year. An hourly job marks items past their validity `Expired`.

`reminderDays` (e.g. `[60, 30, 7]`), `reminderTitle` and `reminderBody` (per language; placeholders `{type}`, `{number}`,
`{expiresOn}`; defaults are stored when left empty) control **expiry reminders**. These are sent hourly to the holder,
or to every active representative of the holding organisation, once per threshold and reset on renewal. If several
thresholds are reached at once, only the most urgent is sent.

`maxTermMonths` is the longest term one issue or renewal may grant (at least `validityMonths`; empty = the validity is also
the maximum).

Messages: commands `IssueRegistryItem` (optional `ParentItemId`, `Months`), `RenewRegistryItem`, `AmendRegistryItem`,
`ChangeRegistryItemStatus`, `NotifyOrganizationRepresentatives`; events `RegistryItemIssued`, `RegistryItemChanged`.

### 3.1c Certificates (Documents module)

| Method | Path | Permission |
|---|---|---|
| GET | `/api/documents/certificates/verify/{code}` → `{ number, title, holderName, issuedAt, expiresAt, status, statusChangedAt }` | public (rate-limited at the gateway) |
| GET | `/api/documents/certificates/mine` | citizen (own and represented organisations) |
| GET | `/api/documents/certificates/{id}/pdf` | owner, representative, or staff with `documents.view` |
| GET | `/api/documents/admin/certificates?applicationId=&itemId=&number=` | `documents.view` |
| POST | `/api/documents/admin/certificates/{id}/revoke` `{ reason }` | `certificates.manage` |
| GET | `/api/documents/admin/certificate-templates` | `documents.view` |
| PUT | `/api/documents/admin/certificate-templates/{code}` `{ name, html, orientation }` | `certificates.manage` |
| POST | `/api/documents/admin/certificate-templates/{code}/active` `{ active }` | `certificates.manage` |
| POST | `/api/documents/admin/certificate-templates/preview` `{ name, html, orientation }` → PDF with sample data | `certificates.manage` |

Status is one of `Valid`, `Suspended`, `Expired`, `Revoked` or `Superseded`; a record's certificates follow the record.
Certificates are issued by `IssueCertificate` (from a process `certificate` step, or from the Registry for record types with
`certificateTemplateCode`). The request is idempotent; a missing layout parks it in the error queue, to be replayed once fixed.
Layout placeholders: `certificate.*` (number, verificationCode, issuedAt, title, holderName), `application.*`, `data.*`,
`item.*`, `|date`, `{{qr}}` and `{{verifyUrl}}`. Scripts, event handlers, frames and external resources are refused.

### 3.2a Connections to external systems

| Method | Path | Permission |
|---|---|---|
| GET | `/api/workflow/connectors` → `[{ code, name, baseUrl, headers, timeoutSeconds, isActive, updatedAt, updatedBy }]` | `workflows.view` |
| PUT | `/api/workflow/connectors/{code}` `{ name, baseUrl, headers, timeoutSeconds }` | `workflows.connectors.manage` |
| POST | `/api/workflow/connectors/{code}/active` `{ active }` | `workflows.connectors.manage` |
| POST | `/api/workflow/connectors/{code}/test` `{ method, path, body? }` → `{ status, succeeded, body, error }` | `workflows.connectors.manage` |

Header values `{secret:Config:Key}` are resolved from configuration on the server. Answers above 256 KB are refused.
In Development, the connection `licensing-dev` points at the registry's mock licensing system.

### 3.2b Assignment, queues and bulk actions

| Method | Path | Permission |
|---|---|---|
| POST | `/api/workflow/tasks/{id}/assign` `{ userId, userName?, names? }` | `tasks.reassign` |
| POST | `/api/workflow/tasks/bulk` `{ action: Assign\|Release, ids: [], userId?, userName?, names? }` → `[{ id, succeeded, error }]` (at most 200) | `tasks.reassign` |
| GET | `/api/workflow/queues` → `[{ queue, leaders: [{ userId, name }], updatedAt, updatedBy }]` | `tasks.view` |
| PUT | `/api/workflow/queues/{queue}` `{ leaders: [{ userId, name }] }` | `tasks.reassign` |

Tasks expose `stepId` and `history: [{ action, at, by, to, note }]`.

### 3.3 Working calendar and SLAs

| Method | Path | Permission |
|---|---|---|
| GET | `/api/workflow/calendar` → `{ timeZoneId, weeklyHours: { day, start, end }[], holidays: { id, from, to, name: L }[], specialPeriods: { id, from, to, start, end, name: L }[], updatedAt, updatedBy }` | `workflows.view` |
| PUT | `/api/workflow/calendar` `{ timeZoneId, weeklyHours }` (a day not listed is closed) | `workflows.calendar.manage` |
| POST / DELETE | `/api/workflow/calendar/holidays` `{ from, to?, name }` / `/holidays/{id}` | `workflows.calendar.manage` |
| POST / DELETE | `/api/workflow/calendar/special-hours` `{ from, to?, start, end, name }` / `/special-hours/{id}` | `workflows.calendar.manage` |

The default (created on first use) is Monday to Thursday 07:30–15:30 and Friday 07:30–12:00, Asia/Dubai. Special
periods (e.g. Ramadan) change the hours of days that are otherwise working days; holidays close a day. Working hours
count actual open time. Working days count whole working days at the same time of day, limited to that day's hours. Tasks expose `dueAt`, `warnAt`,
`slaState` (`None | OnTrack | DueSoon | Overdue`), `escalatedAt` and `escalatedFrom`. The inbox filters with
`GET /api/workflow/tasks?sla=dueSoon|overdue|onTrack`.

## 3b. Reference data — shared lists (Platform host, module "reference")

Lists reused across forms, entity types and services, such as legal forms, sectors and emirates, are managed in the
back office.

| Method | Path | Access |
|---|---|---|
| GET | `/api/reference/lists`, `/api/reference/lists/{code}?parent=` → active items `{ code, labels: L, parentCode }` in order | public (cached 60 s) |
| GET / PUT | `/api/reference/admin/lists[/{code}]` `{ name, description?, parentListCode? }` | `reference.manage` |
| PUT | `/api/reference/admin/lists/{code}/items/{item}` `{ labels, order, parentCode?, externalCodes? }` | `reference.manage` |
| POST | `/api/reference/admin/lists/{code}/items/{item}/active` `{ active }`. Items are deactivated, never deleted. | `reference.manage` |
| GET | `/api/reference/admin/lists/{code}/map?system=&value=`: which item an external system's code maps to (migrations) | `reference.manage` |

**In JSON Schemas**, a string field (or array `items`) can say `"x-dsp-list": "legal-forms"`. The server expands it to
an `enum` of the list's active codes before validating entity profiles and application forms (cached briefly), so
deactivated or unknown values are refused. The portal renders the items with their labels in the user's language.
Lists can be hierarchical (`parentListCode`, e.g. areas under emirates; `?parent=dubai` filters). Each item can carry
external codes (e.g. the old system's value) for the eventual data migration.

## 4. Payments

| Method | Path | Auth | Response |
|---|---|---|---|
| GET | `/api/payments/by-application/{applicationId}` | owner citizen, or `payments.view` | `{ id, applicationId, applicationReference, amount, currency, status: "Pending"\|"Paid"\|"Failed", transactionReference?, paidAt? }` |
| POST | `/api/payments/{id}/pay` | owner citizen | same (mock gateway locally) |

## 5. Documents

| Method | Path | Auth | Body → Response |
|---|---|---|---|
| POST | `/api/documents` | citizen (application owner) | multipart: `applicationId`, `documentType` (document code), optional `documentTypeName` (JSON `L`, e.g. `{"ar":"نسخة جواز السفر","en":"Passport copy"}`), `file` (PDF/JPEG/PNG ≤ 10 MB) → 201 `Document` |
| GET | `/api/documents/by-application/{applicationId}` | owner citizen, or `documents.view` | `Document[]` |
| GET | `/api/documents/{id}/content` | owner citizen, or `documents.view` | file stream |

`Document = { id, applicationId, documentType, documentTypeName: L, fileName, contentType, size, uploadedAt }`

## 6. Notifications

| Method | Path | Auth | Response |
|---|---|---|---|
| GET | `/api/notifications/mine?page=&pageSize=` | citizen | `{ items: { id, type, title: L, body: L, applicationId?, referenceNumber?, createdAt, readAt? }[], page, pageSize, totalCount, unreadCount }` — `type` = application status (`Submitted`, `PendingPayment`, `UnderReview`, `ReturnedForCorrection`, `Approved`, `Rejected`, `Cancelled`) or `Custom` |
| POST | `/api/notifications/{id}/read` · `/api/notifications/read-all` | citizen | → 204 |
| GET | `/api/notifications/types` | *(public, max-age 60)* | `{ code, name: L, description?: L, icon, tone: "Neutral"\|"Info"\|"Success"\|"Warning"\|"Danger", isActive }[]` (active types) |
| GET | `/api/notifications/admin/types` | `notifications.manage` | all types: `{ code, name, description?, icon, tone, emailEnabled, smsEnabled, isActive, isSystem, updatedAt, updatedBy }[]` |
| GET | `/api/notifications/admin/types/icons` | `notifications.manage` | allowed icon keys |
| POST · PUT `/{code}` | `/api/notifications/admin/types` | `notifications.manage` | `{ code (POST only), name: L, description?: L, icon, tone, emailEnabled, smsEnabled }` → type. Errors keyed `code`, `name/<lang>`, `description/<lang>`, `icon`, `tone` |
| DELETE | `/api/notifications/admin/types/{code}` | `notifications.manage` | 204; 409 for system types or types already used by notifications (deactivate instead) |
| POST | `/api/notifications/admin/types/{code}/activate` · `/deactivate` | `notifications.manage` | 204 (`General` can't be deactivated) |

**Notification types are dynamic (database-managed).** System types = the application statuses (`Submitted`, `PendingPayment`, `UnderReview`, `ReturnedForCorrection`, `Approved`, `Rejected`, `Cancelled`) + `General` (fallback). Admins add their own (e.g. `PermitExpiry`) and use them from workflow "Send notification" activities (`NotificationType` input) and process `notification` steps (`notificationType`). Each type sets the icon (closed vocabulary: bell, paper-plane, credit-card, hourglass, magnifying-glass, pencil, check-circle, x-circle, prohibit, info, warning, calendar, clock, file-text, chat, megaphone, shield-check, user, star, gift), the tone, and whether email/SMS are sent (in-app is always on). Unknown or inactive types are delivered as `General`.

## 7. Access (back-office authorization)

| Method | Path | Permission | Body → Response |
|---|---|---|---|
| GET | `/api/access/me` | any staff | `{ userId, name: L, groups: string[], roles: string[] /* role codes */, permissions: string[] }`. Also records the caller in the staff directory (saves only when their name, email or groups changed, or every 12 hours). |
| GET | `/api/access/permissions` | `access.view` | `{ code, group, name: L }[]` |
| GET | `/api/access/roles` | `access.view` | `Role[]` |
| POST | `/api/access/roles` | `access.roles.manage` | `{ code, name: L, description?: L, permissions: string[] }` → 201 `Role` |
| PUT | `/api/access/roles/{id}` | `access.roles.manage` | same body (code immutable) → `Role` |
| DELETE | `/api/access/roles/{id}` | `access.roles.manage` | → 204 (system roles cannot be deleted) |
| GET | `/api/access/assignments?roleId=` | `access.view` | `Assignment[]` |
| POST | `/api/access/assignments` | `access.assignments.manage` | `{ roleId, principalType: "User"\|"Group", principalId, principalName }` → 201 `Assignment` |
| DELETE | `/api/access/assignments/{id}` | `access.assignments.manage` | → 204 |
| GET | `/api/access/staff` | any staff | List of `StaffMember { id, userId, name: L, email?, groups[], source: "SignIn"\|"Added", isActive, createdAt, createdBy, lastSeenAt? }`. Search covers name, email and user id; filters `isActive`, `source`, `group`, `userId`. Pickers ask for `f.isActive=true`. |
| POST | `/api/access/staff` | `access.assignments.manage` | `{ userId, name: L, email? }` → 201 `StaffMember` (someone who has not signed in yet); 409 `Access.DuplicateStaff` |
| PUT | `/api/access/staff/{id}` | `access.assignments.manage` | `{ name: L, email? }` → `StaffMember` (a later sign-in replaces them with the account's details) |
| PUT | `/api/access/staff/{id}/active` | `access.assignments.manage` | `{ isActive }` → `StaffMember`. Hidden members keep their history but are not offered in pickers. |

```ts
type Role = { id: string; code: string; name: L; description?: L; permissions: string[]; isSystem: boolean; assignmentCount: number };
type Assignment = { id: string; roleId: string; roleCode: string; principalType: "User"|"Group"; principalId: string; principalName: string; createdAt: string; createdBy: string };
```
`principalId` is the AD FS `upn`/`sub` for users and the group name or SID (as emitted by the AD FS claim rules) for groups. Role changes apply within one minute (services cache permissions for 60 s).

### Audit log

| Method | Path | Permission | Body / response |
|---|---|---|---|
| GET | `/api/access/audit` | `audit.view` | list (`q`, `sort=at\|module`, default `-at`; `f.module`, `f.actorKind`, `f.action`, `f.actorId`, `f.subject`, `r.at`; facets `module`, `actorKind`) of `AuditEntry` |
| GET | `/api/access/audit/{id}` | `audit.view` | `AuditEntryDetail` |

```ts
type AuditActor = { kind: "staff"|"citizen"|"system"; id?: string; name?: L };
type AuditEntry = { id: string; at: string; module: string; action?: string /* "workflow.complete-task" */; actor: AuditActor; clientAddress?: string; changeCount: number; subjects: string[] /* "Entity:key", first 5 */ };
type AuditEntryDetail = Omit<AuditEntry, "changeCount"|"subjects"> & { traceId?: string; changes: { entity: string; key?: string; operation: "Added"|"Modified"|"Deleted"; fields: { name: string; old?: string; new?: string }[] }[] };
```
`f.subject=ServiceApplication:{id}` lists everything that happened to one record; `f.subject={id}` matches any record with that id.

**How entries are written.** Every module's `DbContext` has an interceptor: on save, the records added, changed or deleted (changed values only, old and new, long values shortened to 300 characters) become one `AuditRecorded` event in the module's own outbox, committed in the same transaction, so a change is audited if and only if it was saved. The actor is the signed-in user (staff or citizen), or `system` for timers and messages from other services. The action is the outermost command running (every command handler is wrapped). The address comes from the first `X-Forwarded-For` value, which the gateway must set, otherwise from the connection. The Access module consumes the events into `access.AuditEntries`, an append-only table. Types marked `[NotAudited]` are left out: derived data such as the search index, and the log itself. Retention and archiving are not set yet.

## 8. Localization — languages, UI text and notification templates (database-managed)

| Method | Path | Auth | Body → Response |
|---|---|---|---|
| GET | `/api/localization/languages` | *(public, cacheable)* | `{ default, languages: [{ code, nativeName, englishName, dir: "ltr"\|"rtl", isRequired }], required: string[] }` — enabled languages in display order |
| GET | `/api/localization/currencies` | *(public, max-age 60)* | `{ default, currencies: [{ code, names: L, units: L, symbol, decimals }] }` — enabled currencies in display order; amounts without a currency use `default` |
| GET · POST · PUT `/{code}` · DELETE `/{code}` | `/api/localization/admin/currencies` | `localization.view` / `localization.edit` | `{ code, names: L, units: L, symbol (≤ 4 chars, e.g. U+20C3; null for none), decimals (0–3), isEnabled, isDefault, sortOrder }`. Rules: one default, which stays enabled and cannot be deleted |
| GET | `/api/localization/resources/{namespace}/{lang}` | *(public, ETag/304, max-age 60)* | flat `{ key: text }` for i18next; namespaces `shared`, `portal`, `backoffice`, `notifications`. Missing keys are omitted (client falls back) |
| GET | `/api/localization/admin/languages` | `localization.view` | all languages incl. disabled: `{ code, nativeName, englishName, direction, isEnabled, isRequired, isDefault, sortOrder }[]` |
| POST · PUT `/{code}` | `/api/localization/admin/languages` | `localization.edit` | same shape → language. Rules: one default; default is enabled + required; required ⇒ enabled |
| DELETE | `/api/localization/admin/languages/{code}` | `localization.edit` | → 204 (not the default) |
| GET | `/api/localization/admin/translations?namespace=&q=&missing={lang}&page=&pageSize=` | `localization.view` | `{ items: [{ namespace, key, values: L, updatedAt, updatedBy }], totalCount, page, pageSize }` |
| PUT · DELETE | `/api/localization/admin/translations/{namespace}/{key}` | `localization.edit` | `{ values: L }` → entry · 204 |
| GET · POST | `/api/localization/admin/translations/export\|import/{namespace}/{lang}` | `localization.edit` | flat JSON ⇄ upsert counts |
| GET | `/api/localization/admin/stats` | `localization.view` | per namespace × enabled language: `{ namespace, language, total, translated }[]` |

Notification templates live in namespace `notifications`: keys `status.{Status}.title`, `status.{Status}.body`, `status.{Status}.noteSuffix` (`{Status}` = application status or `*` for the default), placeholders `{reference}`, `{service}`, `{note}`.

Services cache the language list (refreshed every minute); adding or enabling a language takes effect platform-wide within a minute, and content then requires that language before it can be published.

## 9. Content — portal hero carousel and media

| Method | Path | Auth | Body → Response |
|---|---|---|---|
| GET | `/api/content/hero-slides` | *(public, max-age 60)* | `[{ id, kind: "video"\|"image", sources: [{ url, type }], posterUrl?, imageUrl?, title: L, subtitle?: L, alt: L, cta?: { label: L, href }, durationSeconds }]` — active slides within their schedule, in display order |
| GET | `/api/content/media/{id}` | *(public)* | file stream with **HTTP Range** support (`206` + `Content-Range`, `Accept-Ranges: bytes`; `416` when unsatisfiable), `ETag` (sha-256) with `304` on `If-None-Match`, `Cache-Control: public, max-age=31536000, immutable` |
| GET | `/api/content/admin/hero-slides` | `content.view` | all slides: public shape + `{ sortOrder, isActive, isVisibleNow, startsAt?, endsAt?, videoMediaIds, posterMediaId?, imageMediaId?, updatedAt, updatedBy }` |
| POST · PUT `/{id}` | `/api/content/admin/hero-slides` | `content.edit` | `{ kind, videoMediaIds?, posterMediaId?, imageMediaId?, title: L, subtitle?: L, alt: L, cta?: { label: L, href }, durationSeconds?, startsAt?, endsAt?, isActive }` → slide. Rules: title + alt in every required language (subtitle complete if present); video needs ≥1 source + poster; image needs an image; `durationSeconds` 3–30 (images, default 7); `endsAt > startsAt`; `href` = site path starting with `/` or absolute `https://` URL |
| DELETE | `/api/content/admin/hero-slides/{id}` | `content.edit` | → 204 |
| POST | `/api/content/admin/hero-slides/{id}/activate` · `/deactivate` | `content.edit` | → 204 |
| POST | `/api/content/admin/hero-slides/reorder` | `content.edit` | `{ ids: [...] }` (every slide id once, in the new order) → 204 |
| POST | `/api/content/admin/media` | `content.edit` | multipart `file`: MP4/WebM ≤ 200 MB or JPEG/PNG/WebP ≤ 10 MB (extension must match) → 201 `{ id, kind, fileName, contentType, size, url, uploadedAt }` |
| GET | `/api/content/admin/media?kind=video\|image` | `content.view` | media list |
| DELETE | `/api/content/admin/media/{id}` | `content.edit` | → 204, or 409 if a slide uses it |

Videos play muted (autoplay), so upload web-optimised files without audio: H.264 MP4 with `faststart` (+ optional VP9 WebM listed first), ≤ 1440 px on the long edge, plus a poster image. Changes publish `HeroSlidesChanged`. Development seed media lives in `deploy/seed-media/` — store it with **Git LFS**.
