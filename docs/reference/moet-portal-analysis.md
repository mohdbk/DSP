# MOET e-Services Portal: Design and Feature Reference

Reference site: https://staging-eservices.moet.gov.ae/en (Arabic: `/ar`)
Analysed: 1 December 2026, public pages only. No sign-in, no form submission, no application started.
Purpose: the reference for DSP (Digital Services Platform) portal design, features and Catalog data model.

> **Confidence legend.** **Observed** means seen directly in the DOM, accessibility tree or screenshots. **Estimated** means inferred from screenshots. Hex colours are estimates, because computed styles could not be read. **Implied** means the feature is suggested by labels, routes or API names but sits behind login.

---

## 0. Executive summary

- **Stack (observed from network):** React SPA built with Vite/Rolldown (`/assets/index-*.js`, `react-*.js`, `router-*.js`, lazy chunks `HomePage`, `CatalogPage`, `ServicePage`, `ChatPage`, `SignIn`, `UaePassMark`, `favourites`, `chat`). Public API is `GET /api/v1/catalog?lang=ar|en`, which returns the whole catalogue in one call. The session probe is `GET /api/v1/workspace/session`. Fonts are Inter and Roboto from Google Fonts.
- **Catalogue size:** 113 services in 13 topics, with 3 audiences (Individuals, Businesses, Government entities).
- **Two designs in one app:** **"Horizon"** is the new design and the default. **"Classic"** is described as "As the ministry's site looks today". A user picks one with the "Design" (palette icon) switcher in the header. Both are fully bilingual and support RTL.
- **The portal is a catalogue and guidance front door.** "Start service" opens the legacy transaction platform (`services.economy.ae/m/Pages/CategoryServices.aspx?CategoryID=…`) in a new tab. Authenticated features ("workspace", favourites, tracking) are implied but not visible.
- **AEGOV alignment:** the portal clearly follows the AEGOV look: the aegold accent, Inter type, rounded cards, pill chips, a dark footer, 4-star Global Star Rating badge, U.AE and 171 Tawasul logos, and the WCAG 2.2 AA statement explicitly cites "The UAE Design System". Horizon is a warmer, more editorial take on it, with a cream background, oversized headings and line-art illustrations.

---

## 1. Visual design

### 1.1 Layout grid and containers
- **Container:** content max width is about **1184–1200 px**, centred, with 40 px side gutters at a 1280 px viewport. Content runs from x≈40 to x≈1225 (estimated). The Classic design uses about 20 px gutters and a wider container.
- **Grid:** 12-column behaviour. Typical splits:
  - Home hero is 2 columns (copy and search on the left, video carousel on the right) inside a single rounded white card.
  - "Most requested" is a **bento layout**: one large feature card (about 50%) plus a 2×2 grid of smaller cards.
  - "Browse by topic" is a 4-column tile grid.
  - "Services for you" is a 3-column card grid.
  - Service detail is 3 columns: a left **"On this page"** scroll-spy nav (about 200 px), the main content (about 550 px reading width), and a right **sticky "Ready to apply?" panel** (about 336 px).
- **Spacing:** generous. Sections sit about 96–120 px apart, card padding is about 24–30 px, and the gap between cards is about 16 px (estimated). The scale looks like 4/8-based Tailwind spacing.
- **Radii:** large. Cards are about 24 px, the hero card is about 28 px, and buttons, chips and search inputs are fully rounded pills.

### 1.2 Header (Horizon)
- A thin **gold top bar** (about 6 px, gold gradient) runs above the header (observed).
- **Row 1 (utility and brand)**, on a cream background, about 90 px tall:
  - **Start side:** the UAE emblem with the bilingual "United Arab Emirates / Ministry of Economy & Tourism" lockup, then the **Global Star Rating 4-star badge**, which is a button that opens a dialog explaining the rating and links to moet.gov.ae.
  - **Centre:** the "Search the site" pill search input, about 380 px wide.
  - **End side:** "Log in" (person icon), the Accessibility button (person icon), the language toggle "عربي" (globe icon) and the Design switcher (palette icon).
- **Row 2 (main navigation)**, in a slightly darker cream band, about 60 px tall:
  - Home icon button, then **Services ▾**, **Business and investment ▾**, **Tourism ▾**, **Digital participation ▾**, **Open data ▾** and **About ▾**.
  - Each item has a gold line icon. Each item is a split control: the link goes to the section and a separate chevron button opens the mega menu, as in the accessibility tree ("Services menu" button).
  - The active item shows as a white pill.
- **Sticky behaviour:** on scroll, row 1 hides and row 2 sticks to the top with a search icon at the end (observed).
- A **"Skip to main content"** link is the first focusable element.

### 1.3 Mega menus (observed)
- **Services menu:** a white rounded panel.
  - Left area: "Topics", a 3-column list of 13 topics. Each topic has an icon tile, its name and a service count (for example "Trademark, 37 services").
  - Right column: "Most requested" quick links.
  - See screenshot 07.
- **Business and investment menu:** a vertical sub-nav on the left (Grow in UAE, Entrepreneurship, Regulation of Business, Legislations, International Partnerships), a 2-column icon link list in the middle, and a promotional image card on the right. See screenshot 08.
- **Other menus** (Tourism, Digital participation, Open data, About) mostly link out to www.moet.gov.ae pages.

### 1.4 Hero and search (Home)
- Heading: **"What would you like to do today?"**, where "today?" is in gold. The heading is very large, about 72–80 px, bold, with tight tracking.
- **AI search box ("Ask MOET")**: a textarea-style input, "Describe what you need, in your own words…", with a sparkle icon. It has a **"Speak"** button for voice input through the browser's speech recognition, and a black **"Ask ↑"** pill button.
- **"Try asking"** suggestion chips, for example "How do I register my trademark?", "A shop refused to refund me. What can I do?" and "How do I protect my invention?".
- **Right side:** a "Short films" video carousel (desert and port clips) with a **Pause** control and 5 progress dashes. The Pause control is an accessibility requirement for auto-moving media.

### 1.5 Service cards (exact content)
| Card variant | Where | Content |
|---|---|---|
| **Feature/bento card** | Home "Most requested" | Line-art illustration (gold, concentric arcs), round arrow button in the top corner, **topic label** (small, grey), **service name** (bold heading), **description** truncated to 2–3 lines with an ellipsis, then a meta row: **⏱ processing time** (for example "8 working days", "Instant", "1 working day") and **fee** ("From AED 750" or "No fee") |
| **Catalogue grid card** | `/services` grid view | Same as above: illustration, arrow, topic, name, description (2 lines), divider, time and fee |
| **Compact row card** | Home "Services for you", catalogue list view | Topic icon tile (gold icon on a light gold square), **service name**, then the topic name, time and fee on one line, with a round arrow button at the end |
| **Related card** | Detail "You might also need" | Topic, name, description, time, fee |

When time is unknown (for example Register trademark on cards), the time is omitted and only the fee shows. The whole card is the link, with a heading link for accessibility.

### 1.6 Catalogue listing (`/en/services`)
- Breadcrumb, then an H1 "Services", then a lead sentence: "113 services across 13 topics. Search in your own words, or narrow down by topic and by who you are."
- **Search:** a large pill input, "Search by name, topic or what you need". Search is client-side and reflected in the URL (`?q=renew`).
- **Topic filter:** a horizontally scrollable **chip row** with counts ("All topics 113", "Consumer protection and commercial control 4", …). The URL uses `?topic=trademarks`.
- **Audience filter:** a segmented control (Everyone, Individuals, Businesses, Government entities). The URL uses `?audience=business`.
- **View toggle:** Grid or List (radio group). The URL uses `?view=list`.
- **Result count:** "113 results".
- **List view** groups services by topic. Each group has a section header (icon, topic name, "9 services" badge, and an "All services →" link) and a 2-column list of compact cards.
- The filter bar is **sticky** while scrolling.
- **No sort control and no pagination were observed.** All results render, revealed progressively.

### 1.7 Service detail page structure (`/en/services/{slug}`)
In order (Horizon):
1. **Breadcrumb:** Home › Services › {Topic} › {Service}
2. **Topic chip** (icon and topic name, links to the filtered catalogue)
3. **H1** service name and a **lead description**
4. **Key facts strip** (4 columns, each with a top rule):
   - **Processing time** ("20 working days to study and issue a decision on the application")
   - **Fees** ("From AED **750**", where the number is large and light weight)
   - **How to apply** (channels: "MOET website, MOET smart app")
   - **Availability** ("24 hours")
5. **Left "On this page" nav** (scroll-spy with a gold active bar): Requirements, Documents, Steps, Fees, Sustainable Development Goals, Contact
6. **Right sticky panel "Ready to apply?"** (dark/black card):
   - **Start service ↗** (gold pill, opens a new tab)
   - The note "You will continue on the MOET services platform to sign in and apply."
   - **"Your documents: 11 documents to prepare →"** (anchors to #documents)
   - **"Log in to add to favourites"** (links to `/login?returnUrl=…`)
   - **Share** and **Print** buttons
   - "Updated 6 October 2026"
7. **Conditions and requirements:** a list with green check-circle icons
8. **Required documents:** an **interactive checklist**.
   - A progress ring shows "0 of 11 ready", with "Tick each document as you get it ready. Your progress is saved on this device."
   - Documents are **grouped**: "Core required documents", then "Additional mandatory documents depending on the type of trademark", with sub-groups for each case (Goods and services, Quality mark, Geographical indication (government only), Exhibitions, Collective mark).
   - Items can contain nested bullet sub-requirements.
9. **Steps and procedures:** a vertical timeline with the summary "4 steps for you".
   - Each step has an **actor**: **"You"** steps are numbered (black circle) and **"MOET"** steps are un-numbered (building icon, lighter text).
10. **Service fees:**
    - Fee groups with headings (Examination fees, Publication fees, Registration fees).
    - Each group lists amount and label lines ("AED 750 (Regular Examination)", "AED 2,250 (Expedited…)").
    - A numbered list "Fines will be imposed in the following cases", with highlighted amounts.
11. **Sustainable Development Goals:** UN SDG number badges with names ("Goal 9: Industry, innovation and infrastructure")
12. **"Questions about this service?"** with the customer happiness team's phone and email
13. **"View this service card on moet.gov.ae ↗"** (link to the official service card page)
14. **"You might also need":** 4 related service cards (same topic)
15. Global footer band: **"Was this page helpful?" Yes/No**, plus **Print this page** and **Share this page**

**Extra in Classic** (screenshot 20): the key facts are a 6-tile icon grid:
- Fees, Processing time, **Service type** ("Procedural"), Availability, **Channels**, and **Who can apply** ("Companies, establishments, and individuals")
- Classic also adds an "Overview" anchor and a bottom summary card ("Service information updated …").

The data model therefore also carries **serviceType** and **eligibleApplicants**.

**Not observed on detail pages:** a separate eligibility section (Classic covers it with "Who can apply"), a service FAQ section, a downloadable service-card PDF, a service code or number, and a terms and conditions block.

### 1.8 Footer (observed)
- **Pre-footer band** (cream): "Was this page helpful?" Yes/No with a status message, plus Print and Share page tools.
- **Main footer:** near-black background.
  - Left column: the emblem logo (gold), and the tagline "The services, initiatives and news of the UAE Ministry of Economy and Tourism, in one place."
  - Four link columns with gold headings:
    - **Services:** Service catalogue, Ask MOET, Feedback and complaints, Sitemap
    - **The ministry:** About, Media centre, Open data, Careers, Terminology
    - **Help and contact:** Contact, FAQ, The UAE promise (customer charter), Customer happiness equation
    - **Policies:** Accessibility, Privacy policy, Terms of use, Digital participation policy, Disclaimer, Copyright
  - **Contact pills:** 800 1222, WhatsApp, Email
  - **Social:** X, Instagram, Facebook, LinkedIn, YouTube
  - "© 2026. Ministry of Economy and Tourism. All rights reserved." and "Updated 6 October 2026"
  - **U.AE** and **171 Tawasul** logos (links)
- **Floating "Customer Pulse" button** in the bottom corner (gold circle with a pulse/waveform icon). This is the UAE government Customer Pulse survey widget.
- **Cookie notice:** a "We use essential cookies only" card with a single OK button. It sits bottom-right on desktop and bottom-left in Arabic, and becomes a full-width bottom bar in Classic.

### 1.9 Colours (estimated from screenshots; computed styles were not readable)
| Role | Estimated hex | Notes / AEGOV token |
|---|---|---|
| Page background (Horizon) | `#F7F4EE` – `#F8F6F1` (warm cream) | near `whitely`/`aegold-50` (oklch 0.99 0.01 95) |
| Nav band / pre-footer | `#F1ECE3` | slightly darker cream |
| Surface / cards | `#FFFFFF` with a hairline border `#E8E1D4` | featured card has a pale gold tint and gold border |
| Primary accent (gold) | `#B68A35` (text and icons), CTA fill `#D4B66E`-ish | **AEGOV `aegold-500` ≈ #B68A35**; the CTA on the dark panel is about `aegold-300/400` |
| Text primary | `#1B1A17` (warm near-black) | ≈ `aeblack-950`/`aegold-950` |
| Text secondary | `#5F5A52` / `#6B665E` | |
| Dark surfaces (footer, Apply panel, Ask button) | `#1E1A16` – `#211C17` | warm black |
| Success icon (requirements) | `#2E7D32`-ish green | ≈ `aegreen-600` |
| Classic primary button | `#92722A` (deeper gold) | ≈ `aegold-600/700` |
| Dark mode background | `#15120F` (estimated) | Gold accents kept |

### 1.10 Typography
- **Latin:** **Inter** (loaded from Google Fonts) for headings and body, with Roboto also loaded (likely Classic and body fallback). This matches the AEGOV `inter`/`roboto` font tokens.
- **Arabic:** a geometric Arabic sans. It looks like **Alexandria** (an AEGOV font token) or Noto Kufi Arabic. This is estimated, because the font request was not captured.
- **Scale (estimated at 1280 px):**
  - Hero H1 about 76 px, bold, tight letter-spacing
  - Page H1 about 56–60 px bold
  - Section H2 about 40–48 px bold
  - Card title about 20–22 px semibold (feature card about 40 px)
  - Body and lead 18–20 px
  - Meta and labels 14–15 px grey
- Line length is limited to about 70 characters in detail content.

### 1.11 Iconography and imagery
- **Line icons** with about 1.5 px stroke and rounded caps, in gold. They are Phosphor-like ("regular" weight chunk `regular-*.js` and `icons-*.js`). There is a topic icon set per category (`TopicIcon` chunk) and a site sprite (`site-icons-*.svg`).
- **Illustrations:** custom gold line-art spot illustrations per topic or service (bottle and box for trademark, lightbulb and gear for patents, shopfront for agencies), set over **concentric arc "ripples"**. The same ripple motif appears as a background on "Talk to a person" and Ask MOET.
- Photography and video appear only in the hero carousel.

### 1.12 RTL behaviour (observed, `/ar`)
- The whole layout mirrors: the logo moves to the right, utility controls to the left, and nav order reverses.
- Arrow buttons flip (← in Arabic).
- The cookie card moves to the bottom-left. Breadcrumb chevrons flip.
- Numbers stay in Western Arabic numerals ("750", "20"). In Arabic the processing-time number is shown large on its own ("20" above "يوم عمل…"), and the fee reads "تبدأ من 750 درهم".
- Every route has a localised twin (`/en/services/register-trademark` and `/ar/services/register-trademark`). The language toggle keeps the current page.
- **Content quirk:** AR and EN content are not identical. The Arabic trademark page lists **8** documents versus **11** in English, and processing times differ for related services (logo modification is "5 working days" in EN and "40 يوم عمل" in AR). Content is evidently authored per language rather than as translations of one structured record. **For DSP, model bilingual fields on a single record and validate parity.**

### 1.13 Mobile behaviour
- **Not captured.** The browser window could not be resized below desktop width (the resize call had no effect after 2 attempts).
- From the DOM: there is a hidden "Menu" button and a "More tools" drawer containing the logo, Home and Website tools. The accessibility page says "On a phone, open the menu" for display settings. So on mobile the nav and utility tools collapse into a hamburger drawer.
- The accessibility statement also confirms a single-column reflow at 400% zoom.
- **Action:** capture mobile screenshots manually (Chrome DevTools device mode, 390 px).

### 1.14 AEGOV conformance assessment
| Aspect | Verdict |
|---|---|
| Colour (aegold accent, warm neutrals) | Strong match to AEGOV aegold and whitely palettes |
| Type (Inter and Roboto; Arabic geometric sans) | Matches AEGOV font tokens |
| Gov chrome (emblem lockup, Star Rating, U.AE and 171 logos, Customer Pulse, happiness feedback) | Present, as AEGOV/TDRA guidelines expect |
| Components (breadcrumb, pill buttons, chips, segmented control, cards, accordion-free long page, steps timeline, sticky CTA) | AEGOV-like but custom-styled (Horizon is bespoke and more editorial) |
| Accessibility (WCAG 2.2 AA claim, skip link, landmarks, contrast and text-size tools, reduced motion, dark mode) | Exceeds the AEGOV baseline |
| Classic design | Closer to the current moet.gov.ae (AEGOV v2-style header with a row of icon tools) |

---

## 2. Feature inventory

| # | Feature | Status | Notes |
|---|---|---|---|
| 1 | Service catalogue (113 services) | **Observed** | `/services`, grid and list views |
| 2 | Topics / categories (13) with counts | **Observed** | chips, mega menu, home tiles, sitemap |
| 3 | Audience segmentation (Individuals / Businesses / Government entities) | **Observed** | home "Services for you" and catalogue filter |
| 4 | Keyword search in the catalogue (client-side, URL-synced) | **Observed** | `?q=` |
| 5 | Global site search in the header | **Observed** | "Search the site" |
| 6 | **AI assistant "Ask MOET"** (natural-language search and chat) | **Observed** (entry), answers not tested | `/chat`. It "answers from the ministry's website and services, and links the pages", and claims **"Applies with you – for most services, right in the conversation"** (implied authenticated transactional chat) |
| 7 | Voice input ("Speak") | **Observed** | browser Web Speech API |
| 8 | Suggested questions ("Try asking") | **Observed** | |
| 9 | Most requested services | **Observed** | home and mega menu |
| 10 | Service detail page (rich) | **Observed** | see 1.7 |
| 11 | Interactive required-documents checklist with progress (saved on the device) | **Observed** | localStorage |
| 12 | Steps timeline with actor (You / MOET) | **Observed** | |
| 13 | Fees breakdown and fines | **Observed** | |
| 14 | SDG mapping per service | **Observed** | |
| 15 | Related services ("You might also need") | **Observed** | |
| 16 | Link to the official service card on moet.gov.ae | **Observed** | |
| 17 | "Start service" deep link to the transaction platform | **Observed** | external, new tab |
| 18 | Favourites | **Implied** | "Log in to add to favourites"; `favourites-*.js` chunk |
| 19 | Login with **UAE PASS** | **Observed** (entry) | `/login`: "Sign in with UAE PASS"; "Need a UAE PASS account? Create an account" |
| 20 | Login with a ministry account (username/password), forgot password and forgot username | **Observed** (entry) | |
| 21 | Workspace / dashboard | **Implied** | "track it from your workspace"; `GET /api/v1/workspace/session` |
| 22 | My applications / requests with status tracking | **Implied** | "follow your applications" on the login page |
| 23 | Drafts, payments, receipts, certificates, notifications | **Implied/Unknown** | not visible publicly; payments happen on the legacy platform (steps mention paying fees) |
| 24 | Page feedback "Was this page helpful?" Yes/No | **Observed** | on every page |
| 25 | **Customer Pulse** (UAE Gov survey widget) | **Observed** | floating button |
| 26 | Happiness meter (emoji rating after a transaction) | **Not present** publicly | likely on the transaction platform |
| 27 | Global Star Rating badge and dialog | **Observed** | 4 stars |
| 28 | Talk to a person: call 800 1222, WhatsApp, email, "Request support" (customer support service) | **Observed** | |
| 29 | Feedback and complaints | **Observed** (link) | goes to the `customer-support` service |
| 30 | FAQ, Contact, UAE promise (customer charter), Customer happiness equation | **Observed** (links to moet.gov.ae) | |
| 31 | Accessibility panel: Appearance (Light/Dark/Auto), Contrast (Standard/High), Text size (A/A+/A++ = 100/112/125%), **Read selected text aloud** (On/Off) | **Observed** | settings persisted in cookies and localStorage |
| 32 | Accessibility statement page (WCAG 2.2 AA, known limitations, report a problem) | **Observed** | `/accessibility` |
| 33 | Dark mode and high contrast; honours OS dark, contrast and reduced-motion settings | **Observed** | |
| 34 | Sign-language video | **Not present** | |
| 35 | Language switch (EN/AR) keeping the current page; full RTL | **Observed** | |
| 36 | Design switcher (Horizon / Classic) | **Observed** | a prototype-review feature ("Design Lab"), not needed for DSP |
| 37 | Print page and share page (Web Share) | **Observed** | |
| 38 | Sitemap (all pages and services) | **Observed** | `/sitemap` |
| 39 | Breadcrumbs, skip link, "On this page" scroll-spy | **Observed** | |
| 40 | Cookie notice (essential only, no tracking) | **Observed** | |
| 41 | Classic tools row: AI, search, communication channels, share, "Listen to this page", "Take a tour of the website", settings, login | **Observed** (Classic only) | |
| 42 | Appointments booking | **Not present** | |
| 43 | Document or certificate verification (QR) | **Not present** on this portal | |
| 44 | Open data, media centre, e-participation (polls, surveys) | **Observed** as links out to moet.gov.ae | |
| 45 | "Updated {date}" freshness stamp per page and per service | **Observed** | |

---

## 3. Data model implications (Catalog service)

Attributes visible on the detail page, cards and filters. EN and AR labels are as shown on the site. All text fields need **`{ en, ar }`** values.

| Attribute | EN label | AR label | Type / notes |
|---|---|---|---|
| `slug` | (URL) | (URL) | kebab-case, shared across languages (`register-trademark`) |
| `name` | — | — | localised string |
| `summary` / `description` | lead text | — | localised; truncated on cards |
| `topic` (category) | Topic | — | FK. Topic has `slug`, `name{en,ar}`, `icon`, `serviceCount`, sort order |
| `audiences[]` | Individuals / Businesses / Government entities | أفراد / أعمال / جهات حكومية (labels estimated) | enum set (filter) |
| `eligibleApplicants` | Who can apply | — | localised text ("Companies, establishments, and individuals") (Classic) |
| `serviceType` | Service type | — | enum/text ("Procedural"; others likely Informational/Inquiry) (Classic) |
| `processingTime` | Processing time | مدة الإنجاز | structured `{ value: 20, unit: workingDays/hours/instant, note{en,ar} }` (the AR UI splits the number from the text; values include "Instant") |
| `feeSummary` | Fees | الرسوم | `{ type: from/fixed/none, amount: 750, currency: AED }`; renders "From AED 750" / "No fee" / "بدون رسوم" |
| `feeGroups[]` | Service fees | رسوم الخدمة | `{ title{}, items: [{ amount, label{} }] }` |
| `fines[]` | Fines will be imposed… | تفرض غرامات… | `{ text{}, amounts[] }` (amounts are highlighted) |
| `channels[]` | How to apply / Channels | طريقة التقديم | enum set (Website, Smart app, Service centre…) |
| `availability` | Availability | أوقات تقديم الخدمة | text/enum ("24 hours" / "على مدار الساعة") |
| `requirements[]` | Conditions and requirements | الشروط والمتطلبات / متطلبات تأمين الخدمة | ordered localised rich text (may contain links) |
| `documentGroups[]` | Required documents | الوثائق المطلوبة | `{ title{}, condition?{}, documents: [{ id, text{}, subItems[]{} , mandatory }] }`; the count drives "11 documents to prepare" |
| `steps[]` | Steps and procedures | الخطوات والإجراءات | `{ order, actor: Applicant/Entity, text{} }`; numbering applies only to applicant steps |
| `sdgs[]` | Sustainable Development Goals | أهداف التنمية المستدامة | int 1–17 (lookup table for names) |
| `contact` | Questions about this service? | هل لديك استفسار بشأن هذه الخدمة؟ | phone, email (default from entity) |
| `serviceCardUrl` | View this service card on moet.gov.ae | عرض بطاقة الخدمة على موقع الوزارة | URL |
| `startUrl` / `applyTarget` | Start service | ابدأ الخدمة | external URL **or** internal DSP form/workflow id; plus `requiresLogin` |
| `relatedServices[]` | You might also need | قد تحتاج أيضاً إلى | FK list (defaults to the same topic) |
| `isMostRequested` / `popularityRank` | Most requested | الأكثر طلباً | for home and mega menu |
| `illustration` / `icon` | — | — | asset key per service and topic |
| `updatedAt` | Updated 6 October 2026 | آخر تحديث | date (content freshness) |
| `searchKeywords{en,ar}` | — | — | for catalogue search and the AI assistant |

**Not shown but recommended for DSP** (standard for UAE service cards): `serviceCode`, `owningDepartment`, `legalBasis` (laws and resolutions), `outputs` (certificate or licence issued), `termsAndConditions`, `faqs[]`, `serviceCardPdf`, `status` (active/retired), `publishedVersion`, `eligibilityRules` (machine-readable for the form engine), `slaTarget` (for back-office tracking, separate from the display text), and `parity check` flags for EN/AR.

**API shape:** a single `GET /api/v1/catalog?lang=xx` delivers the full localised catalogue to the SPA, which then filters client-side. That works at around 100 services. DSP's Catalog API should offer both a full-catalogue endpoint (cacheable, ETag) and `GET /services/{slug}`. The response body was **not inspected**: opening the JSON directly was blocked by the environment's permission policy, so field names above are inferred from the UI.

---

## 4. Recommendations for DSP

### MVP (replicate first)
| Feature / element | AEGOV component or pattern |
|---|---|
| Gov header: emblem lockup, search, login, language toggle, accessibility button; sticky main nav with mega menu for Services (topics with counts and most requested) | `aegov-header` / navigation, `aegov-dropdown` (mega menu), `aegov-search` (search input) |
| Bilingual EN/AR with full RTL, route twins `/en/...` and `/ar/...` | AEGOV RTL guidance (`make-rtl` prompt), logical CSS properties |
| Home: hero with search, Most requested cards, Browse by topic tiles, Services for you (audience segmented), Talk to a person | `aegov-card`, `aegov-segmented`/tabs, `aegov-button` |
| Catalogue: search, topic chips with counts, audience filter, grid/list toggle, result count, URL-synced filters | `aegov-chip`/badge, `aegov-input` (search), `aegov-toggle`/button group |
| Service card (topic, name, 2-line summary, time, fee, arrow) | `aegov-card` |
| Service detail: breadcrumb, key-facts strip, "On this page" nav, requirements, **grouped documents checklist**, **steps timeline (actor)**, fees and fines, contact, related, sticky "Ready to apply?" panel with Start service | `aegov-breadcrumb`, `aegov-checkbox`, `aegov-steps`/stepper, `aegov-list`, sticky aside, `aegov-button` (primary) |
| UAE PASS login entry, plus fallback ministry account | AEGOV UAE PASS button pattern |
| Page feedback "Was this page helpful?", Print, Share | `aegov-button` (secondary), status/toast |
| Footer: 4 link columns, contacts, social, copyright, updated date, U.AE and 171 logos | `aegov-footer` |
| Accessibility: skip link, landmarks, text size (100/112/125%), high contrast, dark mode, reduced motion, WCAG 2.2 AA statement page | AEGOV accessibility guidelines (`test-accessibility` prompt) |
| Catalog data model per section 3 (structured fees, time, steps, documents) | — |
| Authenticated workspace: My applications with statuses, drafts, favourites | `aegov-table`, `aegov-badge` (status), `aegov-tabs`, `aegov-pagination` |

### Phase 2
- **AI assistant ("Ask DSP")** with retrieval over the catalogue, suggested prompts, voice input, and later "apply in the conversation".
- Customer Pulse integration and a happiness meter after submission (UAE Gov requirement).
- Global Star Rating badge and dialog; cookie notice (essential only).
- Read-aloud (selected text or the page) and a guided site tour.
- Notifications centre, payments and receipts, certificate download and QR verification, and appointment booking (not in MOET today, but common in UAE portals).
- Sitemap page and service SDG mapping.
- Editorial Horizon touches: line-art topic illustrations with the ripple motif, and a video hero with a pause control.

### Skip
- The Horizon/Classic design switcher. It is an internal "Design Lab" review tool.

### Design token starting point (estimated)
- `--color-bg: #F7F4EE`, `--color-surface: #FFFFFF`, `--color-accent: aegold-500 (#B68A35)`, `--color-accent-strong: aegold-700`, `--color-ink: #1B1A17`, `--color-ink-muted: #6B665E`, `--color-dark: #1E1A16`
- Radius 24 px for cards, pill for controls
- Inter (Latin) and Alexandria or Noto Kufi Arabic (Arabic), per AEGOV font tokens

---

## 5. Screenshots

All screenshots were taken at a 1280×609 viewport (desktop). They are JPEG captures from the browser tool, kept in that format rather than converted to PNG.

| File | Caption |
|---|---|
| ![](screenshots/01-home-hero.jpg) `01-home-hero.jpg` | Home: header (emblem, star badge, search, Log in, accessibility, عربي, design), main nav, AI hero "What would you like to do today?", video carousel, cookie notice |
| `02-home-most-requested.jpg` | Most requested bento cards with line-art illustrations, time and fee |
| `03-home-browse-by-topic.jpg` | Browse by topic tiles and the Ask MOET tile |
| `04-home-services-for-you.jpg` | Services for you: audience segmented control and compact cards |
| `05-home-talk-to-person-feedback.jpg` | Talk to a person contact tiles and "Was this page helpful?" |
| `06-footer.jpg` | Dark footer with link columns and contact pills |
| `07-services-megamenu.jpg` | Services mega menu: 13 topics with counts and Most requested |
| `08-business-megamenu.jpg` | Business and investment mega menu |
| `09-catalogue-top.jpg` | Catalogue header, search, topic chips, audience filter |
| `10-catalogue-grid.jpg` | Catalogue grid cards and sticky filter bar |
| `11-catalogue-list-grouped.jpg` | List view grouped by topic |
| `12-catalogue-search-renew.jpg` | Search results for "renew" |
| `13-detail-header.jpg` | Service detail: breadcrumb, topic chip, title and description |
| `14-detail-key-facts.jpg` | Key-facts strip (processing time, fees, how to apply, availability) |
| `15-detail-fees-sticky-cta.jpg` | Fees section, On this page nav, sticky "Ready to apply?" panel |
| `16-accessibility-panel.jpg` | Accessibility panel: appearance, contrast, text size, read aloud |
| `17-dark-mode.jpg` | Dark appearance |
| `18-design-switcher.jpg` | Design switcher (Horizon / Classic) |
| `19-classic-detail-header.jpg` | Classic design header with tool icons and service header |
| `20-classic-detail-facts.jpg` | Classic key-facts tiles incl. Service type and Who can apply |
| `21-ar-home-cards-rtl.jpg` | Arabic home, mirrored RTL cards and nav |
| `22-ar-detail-rtl.jpg` | Arabic service detail (RTL) |
| `23-login-uaepass.jpg` | Login: Sign in with UAE PASS and a ministry account |
| `24-ask-moet.jpg` | Ask MOET assistant landing page |

**Missing:** mobile (390 px) screenshots, because the window resize had no effect.
