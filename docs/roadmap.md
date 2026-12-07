# DSP roadmap

What is built, what remains, and the order we plan to do it in. Updated 2026-12-04.

## Guiding principle: configurable means database-backed

Anything a ministry might want to change must be **dynamic, stored in the database and editable in the back office**.
That covers business rules, catalogues, texts, calendars, fees, statuses, reasons, templates, numbering, time limits and
notification settings. It must not live in code, `appsettings` or deploy-time configuration. Existing examples: services
(versioned documents), Studio processes, record types, notification types, languages and UI text, roles and permissions,
hero slides. Configuration files are only for infrastructure: connection strings, endpoints and secrets.

When building a feature, ask "would an administrator want to change this?" If yes, model it as data with an admin
screen, a sensible seeded default, and an audit trail of changes.

## Done (verified end to end on the running stack)

- **Modular monolith** with three hosts (Delivery, Platform, Workflow), one database per host and a schema per module, a
  platform-owned outbox and inbox, and Rebus on RabbitMQ (MIT licence; replaced MassTransit).
- **Workflow engine:** Elsa 3 used as the runtime only. The Service Studio edits DSP's own process format, which is
  compiled to Elsa. Steps: status, payment, task, wait for resubmission, notification, condition, parallel branches with
  every join rule, and registry steps.
- **Service Studio:** React Flow canvas, drawer editor, templates, versions and restore.
- **Registry module:**
  - organisations with representatives, authorised services, freezing and versioned profiles;
  - generic record types (licences, branches, certificates…) with numbering, validity, a maximum term and parent types;
  - item history, and hourly expiry.
- **Applying on behalf of an organisation** and about an existing item:
  - checked with the Registry using the citizen's own token;
  - shared with the organisation's current representatives across Applications, Documents and Payments, where viewing is
    open to all of them and acting is limited to those authorised for the service.
- **Applicant-chosen terms** (e.g. renew for 1 to 3 years), enforced by the record type's maximum, and **fees per unit**
  (e.g. per year) on payment steps.
- **Portal and back-office screens** for all of the above. The back office includes Registry admin and the Studio
  registry step.

## Done: demo polish and unified lists (verified end to end)

- **Unified, server-side lists.** Every listing (about 45 endpoints, from the task inbox to dropdown options) uses one
  contract: `q`, `sort`, `page`, `pageSize`, `f.<field>`, ranges, facets (`docs/api-contract.md` §0). The back office
  uses one `DataTable` and a server-searched `ServerCombobox`; the portal uses AEGOV list controls. Nothing is filtered
  or paged in the browser.
- **Critique fixes (impeccable).** All findings of the pre-demo critique are fixed, in both apps and in both
  languages. They include:
  - the phone home page;
  - the officer loop (inbox search, filters and sort; counts; "Next task");
  - payment review and receipt;
  - check-your-answers with server-side drafts;
  - confirmations with reasons;
  - unsaved-changes guards and Studio undo;
  - the form-field builder;
  - the side-by-side certificate layout editor;
  - queue display names and workload;
  - dashboard tiles for officers;
  - the AEGOV type scale;
  - tab contrast;
  - a complete accessibility statement;
  - Customer Pulse feedback stored in the database.
- **Content model and validation.** Document names are short with a separate "Details" field; processing time is a
  value and unit; fee labels don't repeat the amount. Publishing refuses prose in these fields, and migrated seed
  content was cleaned automatically. Catalogue search uses synonyms stored in the database ("trade mark" ↔
  "trademark" ↔ "علامة تجارية") and spacing variants.
- ✅ **Staff directory** for the "assign to" pickers (Administration → Staff directory): staff are recorded when they
  sign in (name, email, groups from their token) and can be added ahead of time, corrected or hidden. Bulk assign, queue
  team leaders and user role assignments pick from it instead of typing ids; tasks keep the assignee's name in every
  language.
- ✅ Media can be edited: rename (extension kept) or replace with a file of the same kind; the id stays, so slides pick up the new file, and addresses carry a content version so caches refresh.
- ✅ Service "Who can apply" and "How to apply" are codes of reference lists (applicant-types, application-channels), checked on save, picked from checklists in the editor and shown as tags in the portal; optional note for conditions.
- ✅ Print: one portal print stylesheet (no site chrome or side panels, paper header, cards kept whole); receipts and certificate checks print only their card.
- ✅ The media library is a server list like every other: search by file name, filter by type (with counts), sort
  (newest, oldest, name, largest) and paging, shown as cards (DataTable's grid mode). Hero slides keep their own
  ordered list on purpose (drag or up/down arrows set the carousel order).
- Still open from the critique: the language switch in the phone header (AEGOV's header has no slot for it).

## Remaining

### 1. Workflow engine gaps (from the OutSystems gap analysis, `docs/migration/outsystems-gap-analysis.md`)

| # | Item | Notes |
|---|---|---|
| 1 | ~~Timers~~ **done** | Timed waits; time-outs on payment, resubmission and tasks (e.g. automatically cancel unpaid applications); reminders before a licence expires. Expiry itself already runs hourly. |
| 2 | ~~SLA engine~~ **done** | Working days and hours, a holiday calendar managed in the back office, warnings before the due time, escalation on breach. Tasks currently only get a due date. |
| 3 | ~~Assignment beyond queues~~ **done** | Reassign, bulk assignment, "same officer as step X". |
| 4 | ~~Conditions on form data~~ **done** | Condition steps test form fields, earlier task outcomes and application facts, several at once with all/any. Services also have **terms checked at submission** (Terms tab in the service editor): conditions on the form with a message per language, checked in the portal before review and by the server at submission and resubmission. |
| 5 | ~~REST call step with connectors~~ **done** | Connections are managed in the back office, and conditions can test the answer. Calls can retry transient failures with back-off (`retries`, 0–5), and the Studio and publishing refuse a missing or inactive connection. |
| 6 | Fee engine and real payment gateway | **Needs a decision: which payment provider the ministry uses.** |
| 7 | ~~Certificates~~ **done** | Layouts are stored in the database and edited in the back office (HTML with placeholders and a preview). PDFs are rendered by Gotenberg. Each certificate has a QR code and public verification, and record certificates follow their record's status. Still open: a UAE PASS e-seal / digital signature on the PDF. |
| 8 | ~~Per-service statuses, rejection-reason lists, correction limited to specific fields~~ **done** | **Own statuses:** a process defines its own statuses under the fixed stages (Studio, Process settings), with a name for officers and one for the applicant; status steps set them, and filters, SLAs and reports keep using the stage. **Reasons and correction scope:** an outcome takes its reasons from a reference list (`rejection-reasons` and `correction-reasons` are seeded, edited under Reference data); the officer ticks them, and the applicant sees them in their language in the portal, the history and the notification. A return for correction can name the parts of the form to fix; the portal locks the rest, and on resubmission the server keeps every other part exactly as it was. Set per outcome in the Studio. |

### 2. Platform

- ~~Virus scanning of uploads (ClamAV)~~ **done**: documents and media are scanned before they are stored; infected files are refused, and uploads are refused (fail closed) when the scanner is down or not configured outside Development. Opt-in local container: `Dsp:ClamAv:Enabled=true`. Production needs a clamd service with signature updates (freshclam) and about 1.5 GB of memory.
- ~~Audit log of staff and citizen actions~~ **done**: every saved change in every module (who, which action, old and new values, address), written through the module's outbox in the same transaction. Back office → Administration → Audit log (`audit.view`). Retention is a back-office setting (`audit.retention.manage`, default 7 years in the log, then the archive keeps entries for good unless a period is set); a daily job moves and deletes in batches, "Apply now" runs it on demand, and the Archive tab browses moved entries.
- Optional: call Catalog in-process from Applications (both run in the Delivery host).

### 3. Registry: dynamic entity types (done)

Organisations are currently a fixed kind of holder. Generalise them into **entity types** defined in the back office,
like record types: organisation, establishment, association, family file, vessel… Each type defines:

- its identifying fields;
- its profile form (JSON Schema);
- whether it needs verification and by whom;
- the representative roles it allows.

Representatives, versioned profiles, applying on behalf of, holding records and shared access then work the same for
every entity type. The existing organisations become entities of type "organisation". Terminology: holders are
**entities**; what they hold are **records**.

### 3a. Entity registration like the OutSystems form (done)

Comparing the OutSystems "Add entity" form showed five changes:

1. ✅ **Registration is a reviewed request started from the citizen's profile** ("My entities → Register"), not from the
   service catalogue. Each entity type names a *hidden* service (published, but never listed, searched or shown). The
   application runs on the normal engine (review, rejection reasons, SLA, notifications, documents) and its Studio
   process ends with a **register entity** registry step. Data is checked with the Registry at submission.
2. ✅ **Per-role rules on entity types**: which roles a registrant may choose (owner, partner, representative, third party…)
   and the longest authorisation period (authorisation letter expiry). Required documents come from the hidden
   service's document groups.
3. ✅ **Representatives' permissions by service category** (e.g. Trademarks, Agencies, Auditing) instead of individual
   services, with "all categories".
4. ✅ **Conditional form fields** (e.g. "Established?" changing which fields appear), from JSON Schema `if`/`then`.
5. ✅ **Licence lookup connector** to fill an established entity from the licensing system (with the REST connector step).

### 3c. Reference data (done)

Lists reused across entity types, services and forms — legal forms, sectors, emirates, nationalities, activity codes,
rejection reasons — managed in the back office instead of repeated inside each JSON Schema:

- **List** (code, names) with **items**: stable code, labels per language, order, active flag (deactivate, never delete),
  optional parent (hierarchies such as emirate → area), and **external codes** (e.g. the OutSystems value) that give
  the migration its old-to-new mapping.
- Forms reference a list (`"x-dsp-list": "legal-forms"`): the portal renders the current items and the server
  validates against them.
- Not for business data: entities, records and applications keep their own tables.

### 3d. Currencies and the Dirham sign — done 2026-12-07

- ✅ **Currency** table in the Localization module (ISO 4217 code, name and unit text per language, decimals, order,
  enabled, exactly one default; AED seeded). Back office → Localization → Currencies.
- ✅ Published to the apps (`GET /api/localization/currencies`, loaded at start like the languages); `formatMoney` writes
  every amount from it (AEGOV pattern via the `common.money` text: "AED 1,500" / "1,500 درهم"). No `'AED'` literals
  left in the apps; a missing currency means the default.
- ✅ The catalogue refuses a paid fee without an enabled currency; the service editor picks from the enabled currencies.
  Workflow payment requests fall back to the default currency from the settings.
- ✅ **Dirham sign** (U+20C3, Unicode 18.0): each currency has an optional sign (AED seeded with it; editable in the back
  office). On screen `money()` shows the sign per the CBUAE guideline v1.0: always left of the number in both languages
  (an isolated LTR group), a no-break space, the numerals' height, baseline and weight, text colour, never together with
  "AED"; screen readers read the currency's name. Plain text (toasts, emails, SMS, the timeline) keeps "AED 50" / "50 درهم".
  The glyph comes from the `dirham` package's font (MIT, covers only U+20C3) until system and brand fonts include it.
- Follow-up: show the sign in PDFs (receipts, certificates) once those are generated server-side.

### 3b. Registry follow-ups

- ✅ Transfer of an entity's ownership (by the owner in the portal, or a `transferOwnership` workflow step); workflow steps
  that add or remove representatives. Representatives are added and recognised by Emirates ID.
- ✅ Public "verify this licence" page: every record has a random verification code (backfilled for older records),
  shown to its holder with a copyable link. `/verify/{code}` accepts certificate and record codes; lookup by number alone
  is refused on purpose, because numbers are sequential.
- Optional: refuse payment of a fee once its application is closed (e.g. cancelled by a time-out).

### 4. Clean-up — done 2026-12-07

Done with the owner's confirmation: only the 3 databases remain, RabbitMQ holds only Rebus objects, the test entity types and
reference lists are gone, and "E2E organisation" is deactivated (it keeps its 69 test applications). The leftovers came from
ad-hoc scripts in earlier sessions, not a repo test suite. Original list:

- The 9 old per-module databases from before the modular monolith.
- Leftover MassTransit queues and exchanges in RabbitMQ.
- 3 test applications stuck in "Submitted" in `dsp_delivery`.
- About 15 duplicate "Family file" entity types and an "E2E organisation" type left by end-to-end test runs. Citizens see
  them all in "What would you like to register?". The test runs should also clean up after themselves.
- 14 reference lists left by test runs (`test-areas-*`, `test-sizes-*`, all named "Areas" or "Sizes"). They crowd the
  Studio's reasons-list picker and the form designer's list picker.

### 4a. Data validation and error messages everywhere (in progress)

Requested 2026-12-07. One consistent way to check data and explain problems, in the portal and the back office.

**Done (step 1, 2026-12-07):**

- ✅ Translatable messages: `Message` (key in the Localization "errors" namespace + English text with `{{placeholders}}`)
  and `FieldErrors`, which collects every field's problems before answering (`Error.Invalid`). The problem response
  writes them in the reader's language (Accept-Language) when it is sent; English is the fallback. Texts are seeded from
  `src/Web/locales/errors/{lang}.json` and editable in Localization → Translations.
- ✅ An unreadable body or value (broken JSON, "abc" for a number) is a 400 naming the field (`decimals`), not a 500,
  in every environment.
- ✅ Currencies use the new model (all problems at once, translated): the pattern for the other modules.
- ✅ Back office: the error summary has the app's translated title, the server's message, and each field error as a
  link to its field (focus moves to the summary after a failed save); toasts show the server's message. Forms no longer
  use the browser's own required/format bubbles (in the browser's language, one at a time): `noValidate` on every form,
  `aria-required` on required fields.
- ✅ Portal: alerts use the app's translated title; form fields report every keystroke (nothing typed is lost on a
  language switch); messages already shown are shown again in the new language after a switch.

- ✅ Forms show a field's errors once it was left, and every error once submitted (not errors for fields not reached).
- ✅ Error-summary links take the error box's red (portal and back office), with a light underline that turns solid on
  hover/focus.
- ✅ Every module moved to the new model (Localization, Content, Catalog, Access, Documents, Notifications, Reference,
  Registry, Workflow, Applications): translatable messages, all problems of a form at once, English and Arabic texts.
  Shared messages (required, missing translation, too long) and the JSON Schema form checks (applications, entity
  profiles) are translated once for all. Registry errors relayed through Applications (registration check, "cannot act
  for") keep their keys, so they too arrive in the reader's language; submission-rule messages are the service owner's
  text in the reader's language. A test fails when the code names a message without a text in every seeded language.
- ✅ Names in several languages are checked on the server as the forms check them (`FieldErrors.RequireText`): every
  required language from the settings, else at least one. Applied to currencies, staff, calendar periods, certificate
  layouts, workflow and registry connections, reference lists and items, entity types and registry item types. The
  back-office error summary names the language of a per-language error ("Name (العربية)") and links to that input.

**To do:**

- Still English only: the Service Studio's process checks (~60 messages, admin only; issues already carry codes), list
  query errors (developer-facing), and Payments (on hold).
- Client checks match the server's for the remaining forms: identifier labels and role names of entity types, the
  Service Studio, and a full audit of every form.
- Server field paths map onto the right fields everywhere, including nested lists (documents, fees, rules, form fields).
- Review error wording for tone (AEGOV error-message guidance), contrast and screen-reader announcements; an audit of
  every form and action in both apps.

### 4b. Language in the address — done 2026-12-07

The portal's language is part of every address: `/en/services/…` and `/ar/services/…`.

- ✅ An address without a language (old links, typed addresses, links in emails) goes to the remembered language (saved
  when the visitor switches), else the browser's, else the default from the language settings; query and anchor are
  kept. The identity provider's return address (`/auth/callback`) stays as it is.
- ✅ Switching language rewrites the prefix on the same page and history entry, without re-mounting it (a half-filled
  form keeps its data); back/forward to an address in another language switches to it.
- ✅ Every raw link carries the language (`localePath()`); the top-bar switch links to the same page in the other language
  (`hreflang`). `<html lang dir>` follows the address (also before first paint), and each page has `<link rel=alternate
  hreflang>` for every enabled language plus `x-default`. Printed pages show the address with its language. Languages
  come from the database settings, so a third language works without code changes.
- How: React Router runs on a stand-in `window` whose `location` hides the prefix and whose `history` adds it
  (`packages/shared/src/routing/pathLanguage.ts`), so routes, `navigate()` and sign-in return paths stay language-free.
- Back office: keeps the remembered choice only (no public links to share or index).
- Not done: an XML sitemap for search engines (the portal has none yet; the human sitemap page exists).

### 5. Housekeeping

- ✅ The repository is under git (github.com/mohdbk/DSP) and deploys a password-protected preview to Railway
  (`deploy/railway.md`).

## Done in the latest phase: timers and SLA (verified end to end)

1. Working calendar: time zone, opening hours **per weekday** (e.g. a short Friday), **special periods** with
   different hours (e.g. Ramadan) and holidays. Stored in the database and managed in the back office.
2. Task SLAs in working hours or days, with warnings and escalation to another queue, run by a monitor in the Workflow module.
3. Timer steps: a timed wait step, and time-outs on payment, resubmission and task steps (a `timedOut` exit).
   Processes may cancel applications (e.g. unpaid after N days).
4. Licence expiry reminders: record types list the days before expiry to remind on, sent to the holder or the
   organisation's representatives.
