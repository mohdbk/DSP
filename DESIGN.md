---
name: Digital Services Platform (portal)
description: The Ministry of Economy & Tourism citizen portal, AEGOV played straight: white cards, hairline borders, gold only where the citizen must act.
colors:
  action-gold: "oklch(0.5632 0.0956 83.8)"
  action-gold-deep: "oklch(0.4922 0.0846 76.73)"
  action-gold-tint: "oklch(0.9904 0.0107 95.16)"
  action-gold-chip: "oklch(0.9402 0.0387 97.45)"
  ink: "oklch(0.2936 0.0112 271.01)"
  ink-secondary: "oklch(0.4273 0.0158 266.54)"
  ink-muted: "oklch(0.5204 0.015 266.6)"
  hairline: "oklch(0.8966 0.0035 247.86)"
  card-white: "oklch(1 0 0)"
  page-grey: "oklch(0.976 0 0)"
typography:
  headline:
    fontFamily: "Inter, ui-sans-serif, system-ui, sans-serif"
    fontSize: "2.125rem"
    fontWeight: 700
    lineHeight: 1.25
    letterSpacing: "-0.025em"
  title:
    fontFamily: "Inter, ui-sans-serif, system-ui, sans-serif"
    fontSize: "1.25rem"
    fontWeight: 700
    lineHeight: 1.35
  body:
    fontFamily: "Roboto, ui-sans-serif, system-ui, sans-serif"
    fontSize: "1rem"
    fontWeight: 400
    lineHeight: 1.55
  label:
    fontFamily: "Roboto, ui-sans-serif, system-ui, sans-serif"
    fontSize: "0.875rem"
    fontWeight: 400
    lineHeight: 1.4
  arabic:
    fontFamily: "'Noto Kufi Arabic', ui-sans-serif, sans-serif"
rounded:
  control: "6px"
  chip: "8px"
  card: "12px"
spacing:
  fact-gap-phone: "12px"
  gap: "16px"
  section-gap: "24px"
  card-pad: "24px"
components:
  button-primary:
    backgroundColor: "{colors.action-gold}"
    textColor: "{colors.card-white}"
    rounded: "{rounded.control}"
    height: "44px"
  button-primary-hover:
    backgroundColor: "{colors.action-gold-deep}"
  button-outline:
    backgroundColor: "{colors.card-white}"
    textColor: "{colors.action-gold-deep}"
    rounded: "{rounded.control}"
    height: "44px"
  card:
    backgroundColor: "{colors.card-white}"
    rounded: "{rounded.card}"
    padding: "{spacing.card-pad}"
  icon-tile:
    backgroundColor: "{colors.action-gold-tint}"
    textColor: "{colors.action-gold-deep}"
    rounded: "{rounded.chip}"
    size: "40px"
  action-card:
    backgroundColor: "{colors.card-white}"
    rounded: "{rounded.card}"
    padding: "{spacing.card-pad}"
---

# Design System: Digital Services Platform (portal)

## Overview

**Creative North Star: "The Ministry Counter"**

The portal is the ministry's service counter, open all day: calm, orderly and the same at every window. It plays the
UAE Government Design System (AEGOV) straight: AEGOV components, AEGOV tokens, AEGOV type. Nothing is reinterpreted
for flavour. A citizen who has used any federal portal recognises every control on sight, and a citizen with low
digital confidence never has to learn a new pattern.

Structure comes from white cards with a single neutral hairline on a pale grey page, never from shadows. Gold, the
AEGOV primary, is reserved for the one thing the citizen must do next. Everything else stays ink on white. The
density is generous on the citizen side: one idea per card, one primary action per page.

This world replaced the earlier "MOET look" (warm surfaces, ringed shadows, gold eyebrows), which survives in code
as the `moet-*` layer in `packages/ui/src/theme.css` and is being retired page by page.

**Key Characteristics:**
- AEGOV components only; the portal composes them and never re-implements one.
- White cards, 1px neutral border, no shadow at rest.
- Gold marks owed action and the active step, nothing decorative.
- Bilingual by construction: logical properties, `bdi` for references, Noto Kufi Arabic under RTL.
- Every container and recurring pattern comes from `@dsp/ui`, never from page-local markup.

## Colors

The national palette as AEGOV ships it: one gold accent on a neutral ink-and-white field.

### Primary
- **Action Gold** (`action-gold`, AEGOV `primary-600`/`aegold-600`): solid primary buttons, the active timeline step, the border of an owed-action card or fact.
- **Deep Gold** (`action-gold-deep`, `aegold-700`): button hover, outline-button text, icons inside icon tiles, breadcrumb links.
- **Gold Tint** (`action-gold-tint`, `aegold-50`) and **Gold Chip** (`action-gold-chip`, `aegold-100`): the fill of icon tiles (tint) and of the owed-action icon (chip).

### Neutral
- **Ink** (`ink`, `aeblack-800`): headings, values, body emphasis.
- **Secondary Ink** (`ink-secondary`, `aeblack-600`): body copy and descriptions.
- **Muted Ink** (`ink-muted`, `aeblack-500`): labels above values, meta lines.
- **Hairline** (`hairline`, `aeblack-100`): every card border and divider.
- **Card White** (`card-white`, `whitely-50`) on **Page Grey** (`page-grey`, `whitely-200`): cards sit one step above the page.

Status colours come from AEGOV's own badges and callouts (aegreen success, aered danger, camel warning, techblue info). Use the component, never the raw ramp.

### Named Rules
**The Owed-Action Rule.** Gold fill appears on at most one button per viewport: the action the citizen owes. Secondary actions are outline or link buttons. Gold also marks the current choice, like the active page in the header: the selected option of a toggle group or filter chip is solid gold, and the other options are light outlines (`neutral-min`). Never black (`neutral-max`) for a selected state. Tabs that switch panels use the AEGOV `simple` (underline) variant.

**The No-Raw-Ramp Rule.** Pages never pick colours by ramp step for meaning. Status goes through AEGOV badges and callouts. Surfaces go through `@dsp/ui` cards.

## Typography

**Display Font:** Inter (with ui-sans-serif, system-ui)
**Body Font:** Roboto (with ui-sans-serif, system-ui)
**Arabic:** Noto Kufi Arabic, switched automatically by AEGOV under `dir="rtl"`

**Character:** AEGOV's own pairing. Inter's tight headings over Roboto's neutral text read as official without being stiff.

### Hierarchy
- **Headline** (700, `text-h4` on phones, `text-h3` 2.125rem from `sm`, line-height 1.25, slight negative tracking): the page's single h1, e.g. the service name on an application.
- **Title** (700, 1.25rem): card headings (`Panel` titles, h2).
- **Fact value** (700, 1.125rem, tabular numerals): the answer inside a `Fact`.
- **Body** (400, 1rem, 1.55): descriptions and copy, capped near 70ch.
- **Label** (400, 0.875rem, muted ink): the term above a value in facts and description lists.

### Named Rules
**The Tabular Numbers Rule.** Reference numbers, amounts, dates and counts use tabular numerals. Reference numbers sit in `<bdi dir="ltr">`.

**The Sized-Heading Rule.** AEGOV's base styles give every `h1` to `h6` a large display size. So every heading in the portal sets its size explicitly: page `text-h4 sm:text-h3`, section `text-xl`, sub-heading `text-base` or `text-lg`. A heading with only `font-semibold` renders at AEGOV's display size.

## Layout

Content sits in `PageContainer` (`aegov-container`, aligned with the AEGOV header, max 1536px). Detail pages run in
three bands: header (breadcrumbs, status badge with reference and date, h1, a page-level action), a `FactGrid`, then
an optional `ActionCard`. Below that, a 2:1 grid on `lg`: the main column carries the content panels, and the aside
carries details, payment and help. Gaps are 16px inside a grid and 24px between panels and bands.

On phones everything stacks. `FactGrid` goes two per row with the first fact across the full width. An owed action
also docks in a fixed bottom bar, and the page pads its foot (`pb-32`) so nothing hides under it.

## Elevation & Depth

Flat. Cards are separated from the grey page by tone and a 1px hairline, never by shadow. Depth appears only where
AEGOV components bring their own: modals, dropdowns and the mobile bottom bar's top border.

### Named Rules
**The Flat Card Rule.** No `box-shadow` on any portal container. The legacy `shadow-moet*` tokens are deprecated; remove them as pages migrate.

## Shapes

Gently rounded. Controls 6px (AEGOV buttons and fields), icon tiles 8px, cards 12px (AEGOV card `lg`). Borders are always
full and 1px. Never a bar down one side of a box: AEGOV callouts carry their own accent edge, and nothing else does.

## Components

All of these live in `@dsp/ui` (`packages/ui/src/Cards.tsx`, `Layout.tsx`). Pages import them and never redefine them locally.

### Buttons
- **Shape:** AEGOV button, 6px corners, 44px tall (`lg` 48px for the owed action).
- **Primary:** solid gold. Exactly one per page: the owed action.
- **Outline:** gold border and text on white for secondary actions (Refresh, Call 800 1222).
- **Link / danger link:** destructive or tertiary actions (Cancel application).
- AEGOV callouts recolour any button slotted into them. Never put an owed action inside a callout: use `ActionCard`.

### Cards / Containers
- **`Panel`:** AEGOV card (`neutral-min`, 1px, `lg`) with an h2 (or h3), an optional `IconTile` before the title and an optional trailing action. The default container for any titled group.
- **`Surface`:** the same card with no heading, for forms and asides.
- **`ActionCard`:** gold-bordered card (`primary` variant) holding the owed action: icon tile, title, one-line reason, solid gold button. One per page, directly under the facts. Anchor id `owed-action`, which list pages link to.
- **`Fact` / `FactGrid`:** key-fact cards, a muted label with an icon over a bold value. `tone="action"` gives the gold border when that fact is something owed.
- **`IconTile`:** 40px (`sm` 32px) gold-tint square with a deep-gold icon. Decorative only.
- **`LinkCard`:** a card that is a single link (service cards, topic tiles, shortcuts, "pages that might help"). The title link is stretched over the whole card. Hover changes the border (AEGOV `hover="standard"`) and nudges the arrow toward the reading direction. Keyboard focus rings the card. Optional `icon`, `badge` and `meta`, with `size` `lg` or `sm`. No lift, no shadow.
- **Field with a button** (verify a code, search): the label, then one row holding the input and its button, then the hint under both. The input, the button and any control beside them (the sort select) use the same AEGOV `size`, so they share one height and top edge. Never offset a button with a guessed margin.
- **`LinkRow`:** one link inside a panel: a small icon tile, a muted label over the value, and an arrow. The whole row is the target and is tinted on hover. Use it for contact channels and for "Required documents / 1 document to prepare".
- **`Inset`:** a quiet grey box for content inside a card, such as a total, a progress summary or a code sample. It is never a card inside a card.
- **`IconTile` tones:** `primary` by default. `info`, `success`, `warning`, `danger` and `neutral` follow a status (for example a notification's kind), and the text beside the tile always states the status too.
- **`InlineEmpty`:** grey inset note for an empty sub-list inside a panel. A full-page empty state uses `EmptyState`.

### Status
- **Badges:** `StatusBadge` and `PaymentStatusBadge` from `@dsp/shared` (AEGOV badges). The status badge leads the header meta line.
- **Callouts:** AEGOV callouts for outcomes (approved success, rejected error) and system notices, never for an owed action.
- **Timeline:** AEGOV vertical timeline for application progress: completed steps in gold with a check, the active step ringed, pending steps numbered in grey.

### Navigation
AEGOV header, mega-menu and breadcrumbs (chevron separator) unchanged.

### Links

Links rest without an underline and show the AEGOV hover (colour shift, plus an underline on plain text links). They are told apart from text by their gold colour, their position (rows, card titles, "View all" with an arrow) or the arrow. One exception: a link inside a running sentence or an error summary keeps its underline at rest, because colour alone is not enough to spot it there (WCAG 1.4.1). A link that leads somewhere ("View all 117 services") is a text link with an arrow, never an outline button.

### Selects

Selects use AEGOV's styled list (`appearance="listbox"`), never the browser's native menu; lists longer than 8 options are searchable. Option values never contain commas (AEGOV reads a comma as a multi-select separator).

### Page titles
Every page sets the browser tab title as **page name | site name | ministry name**, e.g. "My applications | Digital
Services | Ministry of Economy and Tourism"; the home page drops the page name. All three parts and the format itself
are UI text, edited in the back office (Localization → Translations): `app.ministry`, `app.siteName`, `app.titleFormat`,
`app.titleFormatHome` and the `pageTitle.*` names. Strings that mention the ministry nest `$t(app.ministry)`, so a
rename is one edit.
- Page names, headings, buttons, links and navigation labels are in **sentence case**, following AEGOV's Content guideline (designsystem.gov.ae/guidelines/content: sentence case everywhere, no title case in calls to action or headings). Page names match the h1 ("My applications", not "My Applications"). Only proper nouns keep capitals (the ministry, UAE PASS, a service's own name).
- The app layout's `PageTitleProvider` holds a title for every route, so no page is untitled. A new route adds its row.
- A page whose name is data calls `usePageTitle(name)`: the service name, or the service name plus the application reference.
- Error screens name the error, not the page: `LoadProblem` does it for in-page failures, and the router error element uses `formatPageTitle`.

### Motion
Primary lens: subtle production polish (Jakub), with restraint on anything repeated (Emil). Motion lives in the shared
components and the shell, never in pages.
- **Arrival:** `Panel`, `Surface`, `Fact`, `ActionCard` and `EmptyState` carry `enter`, a one-time rise from 8px with a blur that clears (opacity, 4px blur, 300ms, `--ease-moet`). Grids order it with `stagger-children` (50ms steps, capped at 250ms).
- **Change in place:** a `Fact` whose answer changes replays a 240ms `swap-in`, so the change is noticed.
- **Navigation:** header and footer stay still (their own view-transition names, no animation). Content cross-fades (120ms out, 180ms in), and the cards supply the arrival.
- **Overlays:** menus and popovers drop in by 4px over 180ms. The bell nudges once, and its badge pops, only when new notifications arrive.
- **Never animated:** icon tiles, hover on cards that aren't interactive, keyboard-opened UI (beyond AEGOV's own modal), exits, and loops meant to draw attention.
- **Reduced motion** (OS setting or the accessibility panel's `data-motion="reduce"`) turns all of it off; every utility is gated.
- **Enter once:** a list the citizen searches, filters or pages through takes `useEnterOnce(ready)` on its container. Its cards enter with the first results; later results appear at once, because frequent actions don't animate. Skeleton placeholders pulse; they never play the card entrance.
- **`motion-safe:`** in this project reads both the OS setting and the accessibility panel (a custom variant in `theme.css`), so `motion-safe:` hover and feedback motion obeys the panel too. Don't hand-write `@media (prefers-reduced-motion)` in components.

## Do's and Don'ts

### Do:
- **Do** build every container from `Panel`, `Surface`, `ActionCard`, `Fact`/`FactGrid`, `IconTile`, `InlineEmpty` and `EmptyState` in `@dsp/ui`.
- **Do** use AEGOV components (`@aegov/designsystem-react`) for every interactive control. Check the AEGOV MCP for props rather than guessing.
- **Do** state an owed action exactly once on desktop, in the `ActionCard`, plus the phone bottom bar.
- **Do** use AEGOV ramp tokens (`aeblack-*`, `primary-*`, `whitely-*`) for any text colour a component doesn't already set.
- **Do** give every new route a page title, and any data-named page a `usePageTitle` call.
- **Do** rely on the shared components for entrance motion. A page adds `stagger-children` to a grid, nothing more.

### Don't:
- **Don't** hand-roll a bordered, rounded or shadowed box in a page. If no shared component fits, add one to `@dsp/ui`.
- **Don't** use the legacy `moet-*` colours, `shadow-moet*`, `bg-surface*`, `gold-soft` or `rounded-card` in new or migrated code.
- **Don't** put an eyebrow or kicker above a heading.
- **Don't** repeat the same call to action in several places on one screen.
- **Don't** use a one-sided accent bar on a card.
- **Don't** hard-code the ministry or site name in components or strings. Reference `app.ministry` / `app.siteName`.
- **Don't** add page-level entrance animations (`animate-fade-up`, `stagger-N`, `reveal` are gone). That entrance is already in the components. Don't hover-scale icons, and don't use `transition-all`; name the properties you transition.
