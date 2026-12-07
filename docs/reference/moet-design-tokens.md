# MOET e-Services "Horizon" design tokens

These values were extracted from the reference site's source on 1 December 2026: https://staging-eservices.moet.gov.ae/en, in its default "Horizon" design (`<html data-look="horizon">`). They come from the site's own CSS bundles, not from screenshots. Anything marked *computed* was read with `getComputedStyle` on the live page instead.

**Where the CSS lives.** The site is a React and Vite app. The base stylesheet is inlined in the prerendered HTML, about 284 KB of Tailwind v4 output that includes the AEGOV palette. The Horizon look is loaded as separate bundles:

- `HorizonLayout-*.css`: chrome and shared components
- `home-*.css`
- `catalog-*.css`
- `ServicePage-*.css`

**Which design.** Only Horizon is described here. The site's "Classic" look and its design switcher are deliberately left out.

**How DSP uses this file.** DSP started from these values and now keeps its own design layer, the **MOET** look: `moet-*` tokens and utilities in `src/Web/packages/ui/src/theme.css`. The `--hz-*` names below are the reference site's own and are kept here as recorded. Logos, illustrations and fonts were not copied.

---

## 1. Custom properties (`:root[data-look=horizon]`)

### Colours

| Token | Value | Role |
|---|---|---|
| `--hz-canvas` | `#f9f6f2` | Page background (warm cream) |
| `--hz-canvas-2` | `#f2efe8` | Secondary band |
| `--hz-surface` | `#fff` | Cards, tiles, fields |
| `--hz-surface-2` | `#f5f2ec` | Nav band (90% with blur), hover fills, "go" buttons, segmented control background |
| `--surface-3` | `#e9e6de` | |
| `--hz-ink` | `#191511` | Text, primary action background |
| `--hz-ink-2` | `#4e4a43` | Secondary text, leads |
| `--hz-ink-3` | `#68625b` | Muted text, meta, nav carets |
| `--hz-line` | `#1915111a` | Hairlines and card rings |
| `--hz-line-2` | `#19151133` | Stronger rings (fields, chips, secondary buttons) |
| `--hz-gold` | `var(--color-aegold-600)` | Accent (headline "today?", dots, rules) |
| `--hz-gold-text` | `var(--color-aegold-700)` | Gold icons and text (*computed* `#7c5e24`) |
| `--hz-gold-soft` / `-soft-2` | `aegold-50` / `aegold-100` | Icon chips, featured tile, selected tab |
| `--hz-night` | `#1a1712` | Footer and "Ready to apply?" panel |
| `--hz-night-2` | `#2a2620` | Inner surfaces on dark |
| `--hz-night-ink` | `#f7f5f1` | Text on dark |
| `--hz-night-ink-2` | `#c1bdb5` | Secondary text on dark |
| `--hz-night-gold` | `aegold-300` | Footer headings, gold CTA |
| `--hz-night-line` | `#ffffff1f` | Lines on dark |
| `--hz-action` | `var(--hz-ink)` | Primary button and selected chip |
| `--hz-action-hover` | `#39352f` | Primary button hover |
| `--hz-action-ink` | `#fdfcf9` | Text on the action colour |
| `--hz-focus` | `var(--hz-ink)` | Focus rings (2 px) |
| success | `aegreen-700` (soft: `aegreen-50`) | |
| error | `aered-700` (soft: `aered-50`) | |
| `--hz-home-band` | `var(--color-whitely-300)` | "Talk to a person" band |
| Header ID bar | `linear-gradient(to bottom, aegold-400, aegold-600)` | 0.5 rem tall |

### Radii, shadows and layout

| Token | Value |
|---|---|
| `--hz-radius-tile` | `28px` (hero, service tiles, home cards, night panel) |
| `--hz-radius-card` | `20px` (cards, service rows, contact actions) |
| `--hz-radius-field` | `999px` (fields, buttons, chips, nav links) |
| Popover radius | `24px` |
| Segmented control radius | `1.625rem` |
| Icon-chip radius | `14px` (12 px in topic links and catalogue groups) |
| `--hz-shadow` | `0 1px 2px #1915110d` |
| `--hz-shadow-lift` | `0 22px 44px -26px #19151173` |
| `--hz-shadow-pop` | `0 30px 80px -24px #19151173` |
| Card/tile shadow | `0 0 0 1px var(--hz-line), var(--hz-shadow)` |
| Hover lift | `0 0 0 1px var(--hz-line-2), var(--hz-shadow-lift)` plus `translateY(-3px)` |
| `--hz-max` | `80rem` |
| `--hz-pad` | `clamp(1rem, .35rem + 2.8vw, 2.5rem)` |
| `.hz-container` | `max-width: calc(var(--hz-max) + 2 * var(--hz-pad)); padding-inline: var(--hz-pad); margin-inline: auto` |
| `--hz-ease` | `cubic-bezier(.22, 1, .36, 1)` |
| Section padding | `.hz-section`: `clamp(3.5rem, 2rem + 5vw, 6.5rem)`. On the home page: `clamp(2.75rem, 1.6rem + 3.6vw, 5rem)` |

**Breakpoints.** The bundles use the AEGOV and Tailwind breakpoints (`64rem` = lg). The two-row desktop header appears from `64rem` (`.hz-header-slot` is 9.75 rem tall there and 4.25 rem below it).

---

## 2. Typography

**Fonts.** The site loads its fonts from Google Fonts, but DSP takes them from AEGOV base instead.

| Use | Latin | Arabic |
|---|---|---|
| Headings | Inter | Alexandria, then Noto Kufi Arabic |
| Body | Roboto | Noto Kufi Arabic, then Roboto |

**Root size.** `html` is 16 px. `body` is Roboto 16 px with a 1.55 line height (*computed* 24.8 px).

**Global headings.** `:is(h1…h6)` use the display font, letter-spacing `-.028em` and weight 600.

| Class | Size | Line height | Other |
|---|---|---|---|
| `.hz-display` | `clamp(2.5rem, 1.25rem + 4.6vw, 5.25rem)` (78.9 px at 1265 px) | 1.02 | weight 600, tracking `-.045em` |
| `.hz-h1` | `clamp(2.125rem, 1.35rem + 2.7vw, 3.625rem)` | 1.06 | tracking `-.045em` |
| Service title (`.hz-svc-title`) | `clamp(1.875rem, 1.45rem + 1.5vw, 2.75rem)` | 1.15 | 1.4 line height in Arabic |
| `.hz-h2` | `clamp(1.75rem, 1.2rem + 1.8vw, 2.75rem)` | 1.1 | |
| `.hz-h3` | `clamp(1.1875rem, 1.05rem + .45vw, 1.4375rem)` | 1.3 | tracking `-.012em` |
| Home subhead | `clamp(1.125rem, 1.05rem + .3vw, 1.3125rem)` | | |
| Service-page part title | `clamp(1.5rem, 1.2rem + 1vw, 2rem)` | | |
| `.hz-lead` | `clamp(1.0625rem, .97rem + .4vw, 1.3125rem)` | 1.55 | ink-2 |
| `.hz-text` | `1rem` | 1.6 | ink-2 |
| `.hz-small` | `.875rem` | 1.5 | |
| `.hz-num` | | 1 | display font, weight 200, tracking `-.035em`, tabular numbers (used for big figures) |
| `.hz-eyebrow` | `.875rem` | | weight 500, gold-text, with a 7 px gold dot |

---

## 3. Components (selector → key declarations)

### Header

**`.hz-header`**
- Sticky. Its `top` is `-(masthead height + id bar)`, so only the nav band stays on screen.
- `:before` draws the ID bar: 0.5 rem tall, gold gradient.

**`.hz-masthead`**
- Canvas background; *computed* height 88 px.
- Logo is `2.75rem` tall (`3.5rem` inside the masthead).
- The Global Star Rating badge image is `3.25rem`.
- Logo and badge sit 1.25 rem apart.

**`.hz-search`** (the site search in the masthead)
- Pill shape with a surface background, 2.75 rem tall.
- `flex: 0 24rem`, `margin-inline-start: auto`, padding-inline `1rem .75rem`.
- Border is an inset 1 px `line-2` ring. On hover it becomes `ink-3`; on focus, an inset 2 px focus ring.
- Icon in gold-text; input text 0.9375 rem.

**`.hz-tool`** (Log in, accessibility, language)
- Pill, 2.75 rem tall, padding-inline 0.75 rem.
- 0.9375 rem, weight 600.
- Gold-text icon; hover fills with surface-2.

**`.hz-navbar`**
- Background is surface-2 at 90%, with `backdrop-filter: saturate(170%) blur(20px)`.
- *Computed* height 60 px.
- When scrolled, it gets a bottom shadow `0 1px 0 line`.

**`.hz-nav-link`**
- Pill, 2.75 rem tall, padding-inline 0.75 rem (0.5 rem at lg).
- 0.9375 rem (0.875 rem at lg), weight 600, gap 0.5 rem.
- Gold-text site icon.
- Hover fills with surface.
- `[aria-current=page]`: surface background plus an inset 1 px `line` ring.
- The home link is a 44×44 pill.

**`.hz-nav-caret`**
- 2 rem wide, ink-3, pill-shaped.
- Rotates 180° when expanded.

### Mega menu (`.hz-services-pop`)

**Container.** `.hz-pop` (surface, 24 px radius, `0 0 0 1px line` plus pop shadow, padding 0.75 rem) combined with `.hz-mega` (grid `minmax(0,1fr) 18rem`, gap 1.5 rem).

**Topic links**
- `.hz-topics-grid`: `repeat(auto-fill, minmax(15rem, 1fr))`, gap 0.25 rem.
- `.hz-topic-link`: at least 3.5 rem tall, 16 px radius, padding `.5rem .75rem`, gap 0.875 rem, surface-2 on hover.
- Icon chip 2.5 rem with 12 px radius; title weight 500; count 0.8125 rem in ink-3.

**Side column**
- `.hz-mega-title`: 0.875 rem, weight 600, ink-2.
- Service links: at least 2.75 rem tall, 12 px radius, surface-2 on hover.

### Buttons, chips and fields

**Buttons (`.hz-btn`)**
- Pill, at least 2.75 rem tall, padding `.5rem 1.25rem`.
- 0.9375 rem, weight 500; `scale(.98)` while pressed.
- Variants:
  - `-primary`: action background, action-ink text; hover uses action-hover.
  - `-secondary`: surface background with an inset `line-2` ring; the ring turns `ink-3` on hover.
  - `-ghost`: surface-2 on hover.
  - `-gold`: night-gold background, ink text; `aegold-200` on hover.
- `-lg`: 3.25 rem tall, padding-inline 1.625 rem, 1 rem text.

**Chips (`.hz-chip`)**
- Surface background with an inset `line-2` ring.
- 2.75 rem tall, padding-inline 1 rem, 0.9375 rem, weight 500.
- Pressed or current: action background and action-ink text, no ring.
- `.hz-chip-count` is in ink-3, or the inherited colour at 0.7 opacity when the chip is pressed.

**Segmented control (`.hz-seg`)**
- Surface-2 background with an inset `line` ring, 1.625 rem radius, padding and gap 0.25 rem.
- Each option is 2.75 rem tall, padding-inline 1.125 rem, 0.9375 rem, weight 500, ink-2.
- The checked option gets a surface background, ink text and the shadow `0 1px 3px #0000001a, 0 0 0 1px line`.

**Fields (`.hz-field`)**
- Pill with a surface background, at least 3.5 rem tall.
- Shadow `0 0 0 1px line-2, shadow`; padding-inline `1.25rem .375rem`.
- Focus shadow: `0 0 0 2px focus, 0 10px 30px -16px #00000059`.
- `-lg`: 4 rem tall, input text 1.0625 rem.

**Badges (`.hz-badge`)**
- Pill, 1.75 rem tall, padding-inline 0.625 rem, 0.8125 rem, weight 500.
- Default colours: surface-2 background, ink-2 text.
- Gold variant: gold-soft-2 background, gold-text.

**Icon chip (`.hz-icon-chip`):** 2.75 rem square, 14 px radius, gold-soft background, gold-text icon.

**Go button (`.hz-go`):** 2.75 rem circle with a surface-2 background. It turns to the action colours when its card is hovered.

**Breadcrumbs (`.hz-crumbs`)**
- 0.875 rem, ink-3.
- Links are ink-2, underlined in a `line-2` colour.
- The current item is ink, weight 500.

### Cards and tiles

**`.hz-tile`**
- Surface background, 28 px radius, ring plus shadow.
- Padding `clamp(1.25rem, .85rem + 1.3vw, 2rem)`.
- The `-night` variant switches every token to the night palette.

**`.hz-card`:** surface background, 20 px radius, ring plus shadow, padding 1.25 rem.

**Service tile (`.hz-service-tile`)**
- At least 14.5 rem tall, gap 0.875 rem.
- **Art row:** the illustration with a 1 px gold rule at 45% under it, and the go button at the top end.
- **Text:**
  - Topic: 0.875 rem, ink-3.
  - Title: 1.1875 rem, line height 1.3, tracking `-.012em`.
  - Summary: 0.9375 rem, line height 1.55, ink-2, clamped to 2 lines.
- **Meta** sits at the bottom: 0.875 rem in ink-3, with the fee in ink and weight 500.
- **`-plain`** (the catalogue grid version): no art. The go button is absolute at the top end and the meta has a top border.
- **`-featured`:** gold-soft background with an inset gold ring at 26%.
  - Art area at least 13 rem tall.
  - Title `clamp(1.625rem, 1.2rem + 1.4vw, 2.5rem)`.
  - Summary clamped to 3 lines at 1.0625 rem.

**Service row (`.hz-service-row`)**
- A card laid out as a row, padding `1rem 1.125rem 1rem 1rem`, gap 1 rem.
- Title 1.0625 rem with tracking `-.01em`.
- Meta gap `.25rem .875rem`.

### Footer

**`.hz-footer`:** night background, night-ink-2 text.
- Links are night-ink and get a night-gold underline on hover.

**`.hz-footer-top`**
- Grid `minmax(16rem, 1.15fr) 3fr`, gap 4 rem.
- Padding-block `clamp(3rem, 2rem + 3vw, 4.5rem) 2.5rem`.
- The brand logo is 3.25 rem tall, and the tagline under it has a 24 rem max width.

**`.hz-footer-cols`**
- `repeat(auto-fit, minmax(11rem, 1fr))`, gap 2 rem.
- Column headings (`h2`): 0.875 rem, weight 500, night-gold, with tracking reset to 0.
- Links: padding-block 0.5 rem, line height 1.4.

**`.hz-footer-mid`**
- Night-line border above and below, padding-block 1.75 rem.
- Contact pills: at least 2.75 rem tall, inset night-line ring, pill radius.

**`.hz-footer-bottom`**
- 0.875 rem text.
- Holds the copyright and "Updated" date, and the U.AE / 171 marks on light chips (14 px radius).

---

## 4. DOM structure (Horizon)

### Home (`/en`)

1. `header.hz-header`
   - ID bar (`::before`)
   - `.hz-masthead > .hz-container`:
     - `.hz-brand`: logo link and the GSR button
     - `form.hz-search`
     - `.hz-tools`: Log in, accessibility, language, look menu
   - `.hz-navbar > .hz-container > ul.hz-nav-list`:
     - home link
     - Services link and caret
     - Business and investment, Tourism, Digital participation, Open data, About, each with a caret
2. `main > .hz-home`
   1. `section.hz-home-hero > .hz-container > .hz-tile.hz-home-desk` (grid 7fr / 5fr). The ask column holds:
      - `h1.hz-display` "What would you like to do today?", with the last word in gold
      - `form.hz-composer`: textarea, a Speak button and an "Ask ↑" button
      - `.hz-ask-suggestions`: "Try asking" label and chips
      
      The other column is `.hz-home-stage`, a video carousel with a Pause control.
   2. `section.hz-section`:
      - `.hz-head`: `h2` "Services" and a "View all 113 services →" button
      - `h3` "Most requested", then the `.hz-bento` grid: one featured tile spanning 2×2 and 4 plain tiles
      - `h3` "Browse by topic", then `.hz-home-topics`: topic tiles and an "Ask MOET" tile
   3. `section.hz-section`: `h2` "Services for you", the audience segmented control, a 3-column grid of service rows, and an "All N services for X →" link
   4. `section.hz-section`: `h2` "Three steps to apply", then three `h3` cards
   5. `section.hz-home-contact`: `h2` "Talk to a person" on the band background, beside a 2×2 grid of contact actions
3. Rating band ("Was this page helpful?")
4. `footer.hz-footer`: top (brand and columns), mid (contact pills and social links), bottom (copyright and marks)

### Catalogue (`/en/services`)

`.hz-catalog-head` contains, in order:
- breadcrumbs
- `.hz-catalog-title`: `h1.hz-h1` and a `.hz-lead` with the counts
- `.hz-catalog-search`: a `.hz-field-lg`

Then `.hz-catalog-bar` (sticky, canvas at 90% with blur):
- topic chips with counts in `.hz-scroller`
- `.hz-catalog-controls`: the audience `.hz-seg`, and grid/list view as an icon `.hz-seg`

Then `.hz-catalog-body`:
- `.hz-catalog-status` ("113 results")
- either `.hz-catalog-grid` (`auto-fill minmax(18rem, 1fr)`, gap 1 rem, plain service tiles)
- or list mode, `.hz-catalog-groups`: a group head (icon chip, `h2`, count, "All services") above a 2-column list of service rows

### Service detail (`/en/services/{slug}`)

`.hz-svc-head` contains, in order:
1. crumbs
2. `.hz-svc-topic` chip
3. `h1.hz-h1.hz-svc-title`
4. `.hz-svc-intro` (lead)
5. `dl.hz-svc-facts`, an `auto-fit minmax(13rem, 1fr)` grid. Each fact has a `line-2` top rule and puts its value above its label (column-reverse). Values are either a big weight-200 number with a gold unit, or 1.0625 rem text at weight 500.

`.hz-svc-body` is a three-column grid: `12.5rem` table of contents, `minmax(0,1fr)` content (max 46 rem), `21rem` aside, with a 3 rem column gap.

**Table of contents** (sticky)
- A `line-2` rule at the start edge.
- Links are 0.9375 rem in ink-3. The current one is ink at weight 500, with a gold start border.

**Content parts.** Each part is separated by a `line` top border and `clamp(2.5rem, 1.75rem + 2vw, 3.5rem)` of spacing. In order:
- requirements, with green check icons
- documents checklist
- steps
- fees, as groups of "**AED 750** (label)"
- SDGs
- contact cards

**Aside.** `.hz-tile.hz-tile-night.hz-svc-action` (sticky) contains:
- title, 1.375 rem
- gold Start service button with ↗
- a note in night-ink-2
- a documents link: night-2 background, 18 px radius, gold label, count and arrow
- Share and Print buttons
- an "Updated" line with a night-line top border

Below the body: "You might also need", a grid of `auto-fill minmax(17rem, 1fr)`.
