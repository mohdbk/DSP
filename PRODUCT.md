# Product

<!-- impeccable:product-schema 1 -->

## Platform

web

## Users

Two audiences carry equal weight:

- **Portal (public):** UAE citizens and residents, businesses, PROs filing on behalf of several companies, and government
  entities. They find a Ministry of Economy & Tourism service, apply (for themselves or an organisation they represent),
  pay, respond to corrections, and track applications, licences, records and certificates. Many are Arabic-first; many
  use a phone; some have low digital confidence.
- **Back office (staff):** case officers who work an inbox all day (claim, review, decide, next), supervisors who manage
  queues, service designers who build services, forms, processes and certificate layouts, and administrators who
  manage reference data, languages, access and content.

## Product Purpose

DSP (Digital Services Platform) is the Ministry of Economy & Tourism's platform for government e-services: a public
portal and a staff back office on one modular .NET backend with a workflow engine. Success means:

- **Self-service:** citizens and businesses complete services online without calling or visiting; fewer abandoned
  applications and support calls.
- **Officer throughput:** officers decide more applications per day, within SLA, with fewer handoffs.
- **Configurable without code:** ministry staff create and change services, forms, processes, certificates and
  reference data themselves (replacing the OutSystems implementation).
- **Trust and compliance:** citizens trust it as an official government site; it meets AEGOV, WCAG 2.2 AA and UAE
  digital-government requirements (e.g. Customer Pulse feedback).

## Positioning

One configurable platform: every service, form, process, certificate layout, list and text is data in the database,
edited in the back office and published without a code change, while the citizen experience stays consistent,
bilingual and AEGOV-compliant.

## Operating Context

- Citizens sign in with UAE PASS (development uses test personas); many services still hand off to external ministry
  platforms; payments go through a payment gateway.
- Officers work queues with SLAs on a working calendar (Asia/Dubai, per-weekday hours); decisions drive processes that
  issue registry records (licences, registrations) and certificates with public QR verification.
- Organisations (entities) have representatives with roles and permissions by service category.
- Content migrates from OutSystems; the platform improves on it rather than copying it.

## Capabilities and Constraints

- **Portal:** AEGOV Design System (`@aegov/designsystem-react`) is mandatory; React, Tailwind with AEGOV tokens,
  Phosphor icons.
- **Back office:** shadcn/ui components (owned in the app), the AEGOV colour palette mapped onto shadcn variables,
  AEGOV font families, Phosphor icons. Not AEGOV components (except the citizen-form preview).
- Arabic (RTL) and English everywhere, Latin digits in both; UI text is managed in the database.
- Every listing is server-side (search, filter, sort, paging, facets through one list contract).
- Anything configurable is database-backed and editable in the back office.
- Binding rules live in `docs/frontend-standards.md`.

## Brand Commitments

- UAE Government Design System (AEGOV) guidelines are mandatory on the portal.
- Ministry of Economy & Tourism identity is binding: the ministry emblem/logo, the ministry name, and AEGOV gold as the
  primary colour. The current additional "MOET" styling layer (sand surfaces, display type, decorative patterns) is not
  binding and may be replaced.
- Voice: official, plain and reassuring, in British English and Modern Standard Arabic.
- Visual direction (chosen 2026-12-05 in the redesign round): the category standard, a conventional UAE
  government portal and admin console executed to the highest craft level, rather than a distinctive themed world.

## Evidence on Hand

- 118 ministry services migrated from OutSystems (seed documents), 13 topics, reference lists, sample certificate
  layout, hero media (Emirati architecture video/images) in the content store.
- No real testimonials, usage statistics or satisfaction figures exist; none may be invented.

## Product Principles

1. The citizen always knows what happens next, what it costs and how long it takes.
2. An officer's next decision is one step away; the system carries context, not the officer's memory.
3. Configuration is a product surface: staff build services with guided tools, raw JSON/HTML is the escape hatch.
4. Official means trustworthy, not ornamental: clarity, accuracy and accessibility before decoration.
5. Arabic and English are equals in every screen.

## Accessibility & Inclusion

WCAG 2.2 AA in both languages; AEGOV accessibility requirements (accessibility statement, text size, contrast,
reduced motion; the portal has no dark appearance, by decision of 2026-12-06); touch targets of at least 44 px on phones; status never conveyed by colour alone.
