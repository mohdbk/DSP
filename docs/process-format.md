# DSP process format (v1)

A **process** is the workflow of a service, as designed in the Service Studio. It is DSP's own format: the Workflow service
compiles it into an Elsa flowchart when it is published, so neither the Studio nor saved processes depend on Elsa's model.
Swapping the engine later means rewriting the compiler only.

Stored in the Workflow database (`workflow.Processes` / `workflow.ProcessVersions`, draft → published → retired, like service documents) and managed through `/api/workflow/processes` (see the [API contract](api-contract.md#32-service-studio-processes)).

Code: `Dsp.Workflow.Domain/Processes` (format, validator, JSON, `WorkflowProcess` aggregate) · `Dsp.Workflow.Infrastructure/Engine/Processes` (compiler, deployer).
Example: [samples/standard-approval.process.json](samples/standard-approval.process.json), which is the same flow as the
code-first `dsp-default-approval`.

## Shape

```jsonc
{
  "format": 1,
  "id": "standard-approval",            // kebab-case; also the engine definition id that services reference
  "name": { "en": "…", "ar": "…" },     // every text is { "<language>": "<text>" }, all required languages
  "description": { … },                 // optional
  "start": "fee-due",                   // id of the first step
  "steps": [ { "type": "…", "id": "…", "label": { … }, "position": { "x": 0, "y": 0 }, … } ],
  "statuses": [                         // optional: this process's own status names, each under a fixed stage
    { "code": "awaiting-inspection", "stage": "UnderReview",
      "internalName": { … },            // officers (back office)
      "externalName": { … } }           // the applicant (portal, notification title)
  ]
}
```

Each step names the step that comes after it. A missing (or null) next step **ends the process**.

| `type` | Fields | Exits |
|---|---|---|
| `status` | `status` (PendingPayment, UnderReview, ReturnedForCorrection, Approved, Rejected, Cancelled), `statusCode?` (one of the process's `statuses` under that stage), `includeTaskNote` | `next` |
| `payment` | `amount` (default: service fee), `currency` (default: service currency), `quantityField` (path of a number in the application data to multiply the amount by, e.g. `renewal/years` for a fee per year; missing = 1). Requests payment and waits; **skipped when the amount is 0** | `next` |
| `task` | `title`, `instructions`, `queue` (role code), `dueInHours`, `outcomes[]` = `{ code, label, requiresNote, style: primary\|secondary\|danger, reasonList?, reasonsRequired?, selectFields?, next }` (`reasonList`: kebab-case reference list code the officer picks reasons from, e.g. `rejection-reasons`; `selectFields`: the officer ticks the top-level form parts the citizen may change on resubmission) | one per outcome |
| `waitForResubmission` | waits for the citizen to correct and resubmit; optional `timeout` | `next` (+ `onTimeout`) |
| `wait` | `duration`: waits, then continues (cooling-off periods, reminder loops) | `next` |
| `certificate` | `template`: issues a certificate (PDF with a verification QR code) from a layout with the application's data. For licences and other records, set the layout on the record type instead | `next` |
| `rest` | `connector`, `method` (`get` \| `post` \| `put`), `path`, `body?`, `acceptStatuses?`, `retries?`: calls an external system and saves its answer. See "External calls" below | `next`, `onError` (required) |
| `notification` | `notificationType` (back-office type code), `title`, `body`, `audience`: `applicant` (default) \| `representatives` (every active representative of the organisation applied for; the applicant when the application is not for an organisation) | `next` |
| `registry` | `action`: `issue` \| `renew` \| `amend` \| `suspend` \| `resume` \| `revoke` \| `cancel`; `itemType` (issue: registry item type code); `underSubjectItem` (issue: the new item belongs to the item the application is about, e.g. a branch under its licence); `months` (issue and renew: the term; default = the type's validity), `termField` + `termUnit` (`years` \| `months`): the term chosen by the applicant, read from the application data (overrides `months`); `note` (status changes; default = the last task note). See below | `next` |
| `condition` | `conditions: [{ fact, operator, value?, field?, step? }]` (1–10) and `match: all \| any` (default `all`); the older single `condition: {…}` still works. See "Conditions" below | `then`, `else` |

Steps that wait (payment, wait for resubmission, task) take an optional `timeout` (a duration) with an `onTimeout` exit
taken when it passes. A task that times out is cancelled in the inbox, and its outcome is recorded as `TimedOut`, which
counts as a branch's decision inside parallel blocks; the outcome code `TimedOut` is reserved. Tasks take an optional
`sla: { due, warnBefore?, escalateTo? }`. The task shows "due soon" after the warning time. Once overdue it moves to the
`escalateTo` queue and is released from its assignee; it stays open.

A **duration** is `{ "amount": 3, "unit": "hours" | "days" | "workingHours" | "workingDays" }`, between 1 hour and a year.
Working units follow the **working calendar**: time zone, working days, working hours and holidays, stored in the
database and edited in the back office, with opening hours per weekday and special periods such as Ramadan. Working
hours count actual open time. `n` working days means the `n`-th following working day at the same time of day, limited
to that day's hours, so Monday 10:00 plus 1 working day is Tuesday 10:00. Work received after hours starts counting at
the next opening. Timers are stored and fired by the Workflow module's clock
(every 30 seconds; safe across instances).

### Own statuses

The six stages are fixed: lists, filters, dashboards, service levels and reports work on them. A process can name what an
application is waiting for more precisely with its own `statuses`, each under one stage, for example `awaiting-inspection`
under UnderReview. A status step sets one with `statusCode`. The application then shows the officers' name in the back office
and the applicant's name in the portal, its history and the notification title. The next status change without a
`statusCode` returns to the stage's standard name. Two status steps on the same stage with different codes are two real
changes. Validation: codes are kebab-case and unique, the stage must be settable, both names are required in every
required language, and a step's `statusCode` must exist with the step's stage (`status-code-missing`,
`status-stage-mismatch`).

### External calls

A `rest` step calls an external system through a **connection** managed in the back office: a base URL, headers and
a time-out. Header values written as `{secret:Some:Key}` are read from configuration, so secrets never live in the
database. The step's `path` is added to the base URL. The path and the string values in `body` can use placeholders:

- `{field:licence/number}`: a value from the application's form data.
- `{fact:referenceNumber}`: one of `referenceNumber`, `applicationId`, `fee`, `currency`, `serviceCode`,
  `applicantType` or `hasSubjectItem`.

Values are URL-escaped in the path and JSON-escaped in the body.

The answer is saved for the application as `{ status, ok, body, error }`, and later conditions read it with the
fact `stepResult` (`step` = the rest step, `field` = `status`, `ok`, `error` or `body/…`). The call leaves through
`onError` when the system is unreachable, does not answer in time, answers with an error status, or the connection
is missing or inactive. To treat an error status as a normal answer, list it in `acceptStatuses`, e.g. `[404]` for
"no such licence".

`retries` (0–5, default 0) repeats the call after a transient failure: no answer, a time-out, or 408, 429, 502, 503 or
504. Waits are 2, 4, 8, 16 and 30 seconds, or the system's `Retry-After` (at most 60 seconds). Other errors are never
repeated. Leave it at 0 for a `post` or `put` unless the system safely ignores a repeated request. The saved answer
also records `attempts`.

The connection must exist and be switched on: the Studio flags a missing or inactive one
(`rest-connector-missing`, `rest-connector-inactive`) and publishing is refused until it is fixed.

```json
{ "type": "rest", "id": "lookup", "connector": "licensing", "method": "get",
  "path": "/licences/{field:licence/authority}/{field:licence/number}", "acceptStatuses": [404], "retries": 2,
  "next": "check", "onError": "manual-check" }
```

### Conditions

Facts:

- `fee` (number), `currency`, `serviceCode`, `applicantType` (`person` | `organization`), `hasSubjectItem`
  (`true` | `false`): facts about the application.
- `field`: a value in the application's form data at `field`, a slash path such as `renewal/years`.
- `stepResult`: the saved answer of `rest` step `step`, at path `field` (e.g. `status`, `body/licence/active`).
- `taskOutcome`: the outcome code of the latest completed task of task step `step`. It is missing if that step
  has not run.

Operators: `equal`, `notEqual`, `greaterThan`, `greaterThanOrEqual`, `lessThan`, `lessThanOrEqual`, `contains`
(a list holds the value, or a text contains it), `isSet`, `isNotSet` (no value). Number facts don't support
`contains`. Text facts support equal, notEqual, contains, isSet and isNotSet. Fields support every operator.

Values are compared by what they look like. Two numbers compare as numbers, two `yyyy-MM-dd` dates as dates, and
anything else as text, with equality case-insensitive. A missing value is never equal to, greater than or less
than anything; `notEqual` holds for it.

Example: send recent or ungraded certificates to senior review.

```json
{ "type": "condition", "id": "route", "match": "any", "then": "senior", "else": "review", "conditions": [
  { "fact": "field", "field": "certificate/grade", "operator": "isNotSet" },
  { "fact": "field", "field": "certificate/graduationDate", "operator": "greaterThanOrEqual", "value": "2026-01-01" } ] }
```

Tasks take an optional `assignment: { rule, step }`:

- `queue` (default): any member of the queue claims the task.
- `sameOfficerAs`: the officer who completed task step `step` for this application. It may be the step itself, e.g.
  the same reviewer after a correction.
- `leaderOf`: the least busy team leader of the queue that handled `step`. Team leaders per queue are managed in the
  back office.

When a rule finds nobody, the task stays in its queue and its history says why. Every task keeps a history (created,
claimed, released, assigned by whom and why, escalated, completed, timed out, cancelled). Supervisors can assign or
release up to 200 tasks at once.

`includeTaskNote` copies the note from the most recently completed task, such as a rejection reason, into the status history.

### Registry steps

A `registry` step sends a command to the Registry module and continues; the Registry applies it idempotently and parks a
failure in its `registry-error` queue (visible to operators, never silently dropped).

* **Issue** creates an item of `itemType` for whoever the application is for: the organisation (at the profile version the
  citizen applied under) when they applied on its behalf, otherwise the applicant. The item's data is the application's
  current data (kept up to date on resubmission). One application issues at most one item per type, so a replayed step does
  not issue twice. Item types can require a parent type (e.g. `branch` → `trade-licence`); use `underSubjectItem` then.
* **Terms.** A record type has a default validity and an optional **maximum term** (e.g. 12 and 36: "1 to 3 years"). Issue and
  renew grant the step's `months`, or the applicant's choice from `termField`, and the Registry refuses anything above the
  maximum. Also cap the form field (JSON Schema `maximum`) so the applicant cannot ask for more: a refusal at that point
  comes after approval and is parked in `registry-error`. Pair it with a payment step whose `quantityField` is the same
  field for a fee per year.
* **Register entity** (`action: "registerEntity"`) registers the entity described by an entity registration
  application (data convention: `entity`, `representative`, `termsAccepted`). The applicant becomes its main
  representative in the role they chose, and the entity starts active, because the review replaced verification. The
  seeded process `entity-registration` (review task, return for correction with a 10-working-day time-out, reject,
  register and notify) is an ordinary Studio process that administrators can edit.
* **Add representative / remove representative / transfer ownership** (`addRepresentative`, `removeRepresentative`,
  `transferOwnership`) change who represents the entity the application is made for (the applicant must apply on its
  behalf). The person comes from the application data: `person/emiratesId` and `person/name` (`{ en, ar }`). Adding also reads
  `representative/roleCode`, `representative/validUntil`, `representative/allowedCategories` and
  `representative/canManageOthers`. A transfer step's `previousOwnerRole` is the role code the previous owner keeps; leave it
  empty to remove them. Running a step again changes nothing. A refusal (unknown role, bad Emirates ID) is parked in
  `registry-error`, so cap the form fields to match (Emirates ID pattern, role list).
* **Renew / amend / suspend / resume / revoke / cancel** act on the item the application is about (chosen by the citizen when
  applying, checked to be held by them or their organisation). They fault when the application is not about an item —
  guard them with a `hasSubjectItem` condition when the service allows both.

## Validation (publishing is blocked on errors)

* Field rules: ids, texts in every required language, settable statuses, outcome codes unique, styles, queue codes, SLA, currency, facts and operators.
* Every next step exists, no step continues to itself, and every step is reachable from `start`.
* The process can end: at least one step leaves its next step empty.
* **A loop must have a single entry.** Its first step must lie on every path to the step that jumps back. For example, "return for correction → wait → back to *under review*" is fine. A loop you can enter part-way through is not. Elsa needs this to run loops, and it keeps processes readable.
* **Every loop waits for a person**: it must contain a task or a wait-for-resubmission step, so it cannot repeat forever on its own.
* Warning only: no step sets a final status (Approved or Rejected).

## Compilation and versions

* Each step becomes one DSP activity in an Elsa flowchart, with the activity id equal to the step id. Each exit becomes one connection whose port is `Done`, `True`/`False`, or the outcome code.
* Every input is a literal (no C# delegates, no scripts), so Elsa stores the result as plain JSON and loads it with its own JSON materializer.
* Deploying publishes a new Elsa version under the process id, through Elsa's public publisher API. Applications already in progress keep the version they started on. Generated definitions are marked `dsp:source = process` and read-only in Elsa's API. The deployer refuses to overwrite a definition it did not generate, such as a code-first platform workflow.
* `tests/Dsp.Workflow.Engine.Tests` runs compiled processes on a real (in-memory) Elsa runtime: payment, merging branches, return-for-correction loops, two-level send-back, notifications, redeploys.
