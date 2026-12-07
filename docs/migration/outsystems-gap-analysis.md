# OutSystems → DSP: workflow gap analysis and registry model

Source analysed: the decoded OutSystems export at `eservices/OutsystemsDecoded`. It holds 33 `.oap` packages and 83 decoded OML modules for the Ministry of Economy (MoEc) e-services: Agencies, Auditors, CCP, Foreign branches, IP, PJS, Trademarks, Patent/PMP and Common. Analysed 2026-12-04; key claims were spot-checked against `MOE_Common_CS` / `MOE_CommonDef_CS`.

## How the old system works

- **BPT (workflow) footprint:**
  - 163 processes;
  - 597 human activities, 669 automatic activities and 476 decisions;
  - 20 timed waits;
  - 1 sub-process;
  - about 210 scheduled timers.
- **BPT is only the skeleton.** Behaviour lives in a metadata-driven task framework in `MOE_CommonDef_CS` / `MOE_Common_CS`. It is driven by the tables `ExtProcessDef`, `ExtActivityDef` (SLA, reassignment, auto-close), `ExtActivityActionDef` (outcome → request status, mandatory comment, generate certificate) and `Task`.
- **There are no parallel paths.** Sequential multi-level approval chains are common. Committees exist but don't vote.

## What DSP needs (priority order)

| # | Gap | Notes |
|---|---|---|
| 1 | **Organisation registry and representatives** | Organisation (trade licence, issuing authority, NER id, legal form, status) with branches, activities (ISIC) and versioned snapshots. `OrganizationRepresentative` covers type, main representative, may-manage-others, authorisation letter with expiry, freeze period, and allowed services or categories. Applications act *on behalf of* an organisation version. |
| 2 | **Registry items (licences, certificates, registrations)** | Generic record: type, number, holder parties (several owners and beneficiaries), status, issue/expiry, renewals, freeze, cancellation, history. It is the target of renew / amend / cancel / freeze / transfer / mortgage services. |
| 3 | **Timers and deadlines** | Timed waits (objection or grace windows); auto-close or cancel when the citizen does not act (unpaid, draft expiry); scheduled lifecycle jobs (multi-stage expiry notices, auto-expire, cancel after grace period). |
| 4 | **SLA engine** | Business days with a holiday calendar, approaching-SLA warning, breach escalation to a user or role. |
| 5 | **Assignment beyond role queues** | Claim, release, manual and bulk reassign; assign-to expressions (same officer as step X, group leader of the previous actor, another party); reassignment when a representative changes. |
| 6 | **Process data in decisions** | Most of the 476 decisions test application data or earlier results. |
| 7 | **Fee engine and real gateway** | Fee catalogue (gateway code, unit × quantity, caps, VAT, exemptions such as PoD/SME, late penalties); several payments per process; bulk payment. |
| 8 | **Certificates** | HTML template → PDF, verification number + QR code, UAE PASS e-seal, stored with the registry item. |
| 9 | **Integration (REST) step + connectors** | NER / trade licence, ICP person inquiry, good conduct (police), MOHRE, MOJ, MOFAIC, insurance, payment, WIPO. The integration modules are not in the export: protocols and endpoints must be confirmed. |
| 10 | **Richer status and correction model** | Per-service statuses with internal and external names, outcome → status mapping, rejection-reason catalogues, field/tab-scoped return for correction, service rules (blocker services, max drafts or in-progress requests). |

Also used: inspections and hearings (appointments), publication with an objection period, a reusable document wallet with versioning and expiry, staff submitting on behalf of a citizen (OTP consent), and an audit trail (`RequestHistory`, `AuditLog`).

## Old registry model (for reference)

- **Parties:**
  - `ExtendedUser` is the person profile (Emirates ID, passport, ICP fields; changes approved via `ExtendedUserVersion`).
  - `Organization` has `OrganizationBranches`, `OrganizationActivity` (ISIC), `OrganizationContactDetail` and `OrganizationModuleUsage` (registration number per domain).
  - Snapshots live in `OrganizationVersion*`; requests and licences point to a version.
  - `ExternalOrganization` / `ExternalIndiviual` are third parties without accounts.
- **Representation:** `OrganizationRepresentative` (user ↔ organisation) is scoped by `RepresentativesAllowedServices` / `Categories`. Changes go through `RepresentativeRequest` processes; timers expire letters and unfreeze.
- **Requests:** `RequesterId`, `OrganizationId` + `OrganizationVersionId`, `BeneficiaryUserId`, `MediatorId` (staff proxy), `OwnerItemId` (the registry item affected); `RequesterType` and `PartyType`.
- **Registry items:** one table per domain (`Agency`, `Auditor`, `ForeignBranch`, `PJSOrganization`, `TradeMark` with owners, beneficiaries and sublicences…), each with history. Issued output is a generic `Certificate` with a verification number.

DSP replaces the per-domain tables with one generic, schema-driven registry. Record types are defined in the database with a JSON Schema, just as services are.

## Already covered by DSP

- Human tasks with outcomes.
- Citizen pay / correct steps.
- Template notifications.
- Sequential approval chains.
- Parallel branches with all / any / count / vote joins (beyond what the old system had).
- Versioned process designer.
