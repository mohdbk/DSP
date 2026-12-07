# Frontend standards (portal & back office)

Binding rules for `src/Web`. They are enforced by `npm run lint` (oxlint + `scripts/check-ui.mjs`) wherever a rule can be checked mechanically.

## 1. Stack — per app

| Concern | **Portal** (`apps/portal`, citizens) | **Back office** (`apps/backoffice`, staff) |
|---|---|---|
| UI components | **AEGOV Design System** via `@aegov/designsystem-react` (mandatory for public UAE government sites); `@dsp/ui` only composes AEGOV components | **shadcn/ui** (Radix primitives), components owned in `apps/backoffice/src/components/ui` (shadcn convention) |
| Visual language | AEGOV design guidelines in full (§2) + the MOET look (our own layer on top of AEGOV, `moet-*` tokens in `packages/ui/src/theme.css`) | **AEGOV colour palette only** (mapped onto shadcn's CSS variables: `--primary` = aegold, neutrals = aeblack, destructive = aered, success = aegreen…) and AEGOV font families (Arabic support); layout/density is shadcn's |
| Icons | **Phosphor only** (`@phosphor-icons/react`) | **Phosphor only** — replace shadcn's default `lucide-react` everywhere |
| Styling | Tailwind CSS v4 + AEGOV tokens (no arbitrary values, no default palettes) | Tailwind CSS v4 + shadcn variables mapped to AEGOV palette (no default Tailwind palettes or hex outside the theme file) |
| Routing | React Router (+ `useAegovRouterLinks` for AEGOV hrefs) | React Router |
| JSON-Schema forms | RJSF engine + AEGOV form theme | RJSF engine + shadcn form theme for staff-facing forms; the service editor's **citizen form preview** renders with the portal's AEGOV theme so staff see exactly what citizens see |
| Forbidden | React Aria, shadcn/Radix, other UI libs, raw `<button|input|select|textarea|dialog|details>` (tables allowed), non-Phosphor icons/inline `<svg>` icons | React Aria, MUI/Chakra/Mantine/Headless UI/Ariakit, AEGOV components (except the citizen-form preview), `lucide-react` / other icon libs |

Common to both: TypeScript, React 19, Vite, i18next with database-managed UI text (`/api/localization/resources`), languages from `/api/localization/languages`, logical (RTL-safe) utilities, `@dsp/shared` for API client, auth and i18n.

## 2. AEGOV compliance (portal)

We follow the UAE Design System (AEGOV 4.x) usage rules (MCP resource `aegov://guidelines`) and design guidelines in full.

**Tokens**
- Text sizes only: `text-xs … text-3xl`, `text-h6 … text-h1`, `text-display`. Never `text-4xl`+ or arbitrary sizes.
- Colours only from AEGOV palettes (`aegold`, `aeblack`, `aered`, `aegreen`, …) and the semantic `primary`, `secondary`, `primary-support`, `secondary-support`. Never `red-*`, `blue-*`, `gray-*` … or hex.
- Layout: `aegov-container` inside every full-width section; Tailwind spacing scale; **no arbitrary values** (`w-[…]`, `grid-cols-[…]`) — add a named token to the theme if something is genuinely missing.
- Dark mode is class-based (`html.dark` + `dark:`).

**RTL & bilingual**
- `lang`/`dir` on `<html>` (AEGOV components switch fonts, strings and mirroring from the nearest `lang`/`dir`).
- Logical utilities only: `ms-/me-`, `ps-/pe-`, `start-/end-`, `text-start/end`, `rounded-s/e`, `border-s/e`.
- Mirror directional icons with `rtl:-scale-x-100`; never mirror clocks, check marks or logos.
- Every user-facing string exists in both languages.

**Accessibility (WCAG 2.2 AA in both languages)**
- Every control has a visible label; icon-only buttons have `aria-label`.
- Never convey status/errors by colour alone (badges carry text; errors carry an icon + text).
- One `h1` per page, headings in order; landmarks (`header`, `nav`, `main`, `footer`); skip link.
- Visible focus ring on every interactive element; touch targets ≥ 44 px on mobile.

**Actions**
- One solid primary button per view; secondary/tertiary for the rest; destructive actions use the danger style and confirm in a dialog.
- Labels: verb first, ≤ 4 words, sentence case, British English ("Submit application", not "SUBMIT").
- Loading: keep the label, show a spinner (`isPending`), don't disable silently.
- Links navigate, buttons act.
- Portal links carry the language (`/en/…`, `/ar/…`): write raw links as `href={localePath('/services')}` (AEGOV links,
  `<a>`); `navigate('/x')`, `<Navigate>` and `useLocation()` stay language-free, because the router runs on a stand-in
  window that hides the prefix (`packages/shared/src/routing/pathLanguage.ts`). Keep link data (`href:` in arrays) without
  the language and wrap it where it is rendered.

**Forms**
- Validate on blur, change and submit — never on every keystroke. On a failed submit, focus the first invalid field and show an error summary.
- Show an error message every time a field is invalid; the hint stays visible beside it.
- Mark optional fields "(optional)" rather than starring required ones, unless most fields are optional.
- UAE data uses the AEGOV patterns: Emirates ID (`784-YYYY-NNNNNNN-C`), contact number (+971), name, address, date, currency.

**Content**
- Digits: **Latin digits (0-9) in every language**, Arabic included (every `Intl` formatter passes `numberingSystem: 'latn'`; inputs still accept Arabic-Indic digits and normalise them).
- Dates: "11 November 2026" (`11 نوفمبر 2026` in Arabic); amounts: "AED 1,500" (AEGOV currency pattern / Dirham symbol where specified).
- Citizen sign-in is UAE PASS only (production); the development persona sign-in exists only when `VITE_AUTH_MODE=dev`.
- Required government features: accessibility statement page, accessibility tools (text size, contrast, dark mode), Customer Pulse / "Was this page helpful?", privacy & terms pages.

## 3. Icons

* **Phosphor Icons only, everywhere** (AEGOV standard) via `@phosphor-icons/react` — no other icon library, no hand-drawn/inline `<svg>` icons, no icon fonts or emoji as icons. The only non-Phosphor graphics allowed are brand assets (logos) and AEGOV's own built-in artwork (e.g. the GSR badge), inline SVG with `currentColor`, sized with `size-*` utilities (16/20/24 px in UI; 32–48 px for feature/empty-state icons).
* Weight: `regular` by default; `fill` only for the active/selected state of the same icon; `duotone` allowed for large decorative feature icons. Don't mix weights within one group.
* Decorative icons next to text get `aria-hidden="true"`; icon-only buttons need an accessible name (AEGOV `is-icon` + `aria-label`).
* Directional icons (arrows, carets, "next/back") mirror in RTL with `rtl:-scale-x-100`; clocks, checks, logos and brand marks never mirror.
* Status always pairs icon **and** text (never colour or icon alone).
* Topic/service icons come from a single mapping (`@dsp/ui` `iconFor(key)`), so the `icon` keys in service documents stay a closed vocabulary.

## 4. Motion

* CSS only (Tailwind transitions + keyframes defined in the theme) and the browser View Transitions API through React Router (`viewTransition`). No animation libraries.
* Purposeful and short: 150–250 ms for hover/press/focus, 250–400 ms for entering content; ease-out to enter, ease-in to leave; animate `opacity`/`transform` only.
* Every animation is wrapped in `motion-safe:` (or disabled under `motion-reduce:`) **and** switched off by the accessibility panel's reduced-motion setting.
* Never animate content that's being read (no marquees or parallax); no infinite animations except loading indicators and the hero media below.
* **Hero carousel exception** (managed in the back office): muted, captionless background video/images only; a visible **pause/play** control (WCAG 2.2.2), previous/next and slide indicators with accessible names; advance when a video ends or after the slide duration; pause on hover/focus and when the tab is hidden; under reduced motion show posters without autoplay or auto-advance. Text over media must keep AA contrast (scrim).

## 5. Loading states

* **No layout shift.** While data loads, render the same sections and components you render with data, so nothing moves when it arrives. Don't hide a section until its data is known to be empty.
* **Auto skeletons, not hand-drawn ones.** Wrap the real component in `<Loadable loading={…}>` (or `AutoSkeleton`) from `@dsp/ui`, and feed it placeholder data. It keeps the component's exact geometry and paints it as a skeleton: surfaces stay, each text line becomes a bar, icons are hidden. Change the component and its skeleton changes with it.
* **Auto placeholders.** Get the placeholder data from `usePlaceholders(key, data, fallback, { remember })` in `@dsp/shared`. With `remember`, it reuses the last response's shape (item count and text lengths), so the skeleton matches what's coming. On a first visit it uses `fallback()`. Use `remember` for **public data only** (the catalogue). A signed-in user's data always gets generated placeholders.
* Skeletons appear after 300 ms (`skeleton-delay`), so fast loads never flash. Put `role="status"` and the loading label on the list around them; the skeletons themselves are `aria-hidden` and `inert`.
* To try a slow network against the mock catalogue, set `localStorage['dsp.mockDelay']` (ms).

## 6. Lists

* Every list is server-side: search, filters, sort, paging and facet counts come from the API's list contract
  (`docs/api-contract.md` §0). Never sort, filter or paginate a fetched list in the browser.
* Use the shared `useServerList` hook (`@dsp/shared`): its state lives in the URL (`?q=&sort=&page=&f.<field>=`),
  the search is debounced, and the previous page stays visible while the next loads.
* Back office: the `DataTable` component (columns declare sorting and filters; facet counts feed the filter
  options). Pickers that load data use the server-searched `ServerCombobox`.
* Portal: the AEGOV list controls (search, filter chips with counts, sort, AEGOV pagination).
