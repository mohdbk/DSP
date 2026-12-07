# DSP web frontends

This npm workspace holds the web frontends of the DSP Digital Services Platform. The binding UI rules are in `docs/frontend-standards.md`.

```
src/Web/
  locales/{shared|portal|backoffice}/{lang}.json   bundled UI strings (fallback + Localization-service seed)
  packages/ui/        @dsp/ui      compositions of AEGOV components, the MOET Tailwind theme (theme.css),
                                   the JSON-Schema form theme (RJSF -> AEGOV), BrandLogo, native DataTable
  packages/shared/    @dsp/shared  API client + contract types, OIDC / dev sign-in, N-language i18n,
                                   useAegovRouterLinks, status badges, timeline, display settings
  apps/portal/        @dsp/portal      citizen portal   (dev port PORT || 5273)
  apps/backoffice/    @dsp/backoffice  staff back office (dev port PORT || 5274)
  scripts/check-ui.mjs                 UI standards guard (part of npm run lint)
```

## Stack

- **UI components:** AEGOV Design System web components through `@aegov/designsystem-react`. Each wrapper registers its own element, so React apps do not call `defineCustomElements()`.
- **Styling:** Tailwind CSS v4 with the AEGOV tokens. The MOET tokens and utilities come from the reference portal (`docs/reference/moet-design-tokens.md`).
- **Routing:** React Router. `useAegovRouterLinks` routes same-origin clicks on AEGOV links client-side.
- **Forms:** RJSF (engine only) with ajv8 and JSON Schema draft-07. Every widget, template and button renders AEGOV form components, including the UAE patterns Emirates ID (`ui:widget: emiratesId`) and contact number (`contactNumber`).
- **Auth:** `react-oidc-context` with `oidc-client-ts`: IdentityServer for the portal, AD FS for the back office. With `VITE_AUTH_MODE=dev`, a persona sign-in page replaces them.

## Develop

```bash
cd src/Web
npm install
npm run dev:portal        # http://localhost:5273
npm run dev:backoffice    # http://localhost:5274
npm run build             # type-check + build every workspace
npm run lint              # check-ui guard + oxlint in every workspace
```

The dev servers proxy `/api` and `/dev/token` to the gateway. The target is the first of these that is set:

1. `services__gateway__https__0`
2. `services__gateway__http__0`
3. `GATEWAY_URL`
4. `http://localhost:8080`

Under .NET Aspire, `AddViteApp` runs `npm run dev` and injects `PORT`.

## Languages and UI text

- **Languages:** `GET /api/localization/languages` lists the enabled languages (code, native name, `dir`, required). The language switcher, `<html lang dir>` and the per-language editor inputs are all built from that list.
- **UI strings:** i18next uses two namespaces per app: the app namespace, falling back to `shared`. The bundled `locales/*` files are the fallback. Strings managed in the Localization service (`GET /api/localization/resources/{ns}/{lang}`) are merged over them at runtime and cached with their ETag. Missing keys fall back to the default language, then English.
- **Localised data:** API values are `L = Record<lang, string>`. `useLocale().l(value)` picks the current language, then the default, then English. Dates use the AEGOV pattern ("11 November 2026"); amounts use the locale's currency pattern ("AED 1,500").
- **Back office:** staff edit languages, translations and notification templates under **Languages and translations**.

**After you change any file in `locales/`, the backend must be rebuilt and reseeded:** the Localization service embeds these files at build time.

## Configuration

Each app's `.env.example` documents its build-time `VITE_*` variables:

- auth mode
- OIDC authority, client id and scope
- `acr_values` (portal) / `resource` (back office)
- `VITE_CATALOG_SOURCE` (portal only)

## Docker

The build context is `src/Web`.

```bash
docker build -f src/Web/apps/portal/Dockerfile -t dsp-portal src/Web
docker build -f src/Web/apps/backoffice/Dockerfile -t dsp-backoffice src/Web
```

Each image builds with `node:22-alpine` and serves through `nginx:alpine` on port 80 with an SPA fallback. nginx proxies `/api/` and `/dev/token` to `http://gateway:8080` and allows request bodies up to 20 MB.
