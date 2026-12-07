import { AppAuthProvider, AppProviders, createUserManager, enablePathLanguage, getLanguageConfig, initDisplaySettings, initI18n, isUnprefixed, languageWindow, loadCurrencyConfig, loadLanguageConfig, localePath, preferredLanguage, splitLanguage } from '@dsp/shared'
import i18n from 'i18next'
import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { RouterProvider, createBrowserRouter } from 'react-router'
import App from './App'
import { RouteError } from './components/RouteError'
import { config } from './config'
import { DEV_TOKEN_KEY } from './devPersonas'
import ar from '../../../locales/portal/ar.json'
import en from '../../../locales/portal/en.json'
import './index.css'

// Enabled languages come from GET /api/localization/languages (fallback: ar + en). Bundled UI strings
// (src/Web/locales/portal/{lang}.json) are the fallback; the Localization service overrides them at runtime.
await Promise.all([loadLanguageConfig(), loadCurrencyConfig()])
// Language in the address (/en/…, /ar/…; roadmap 4b). An address without one (old links, typed addresses) goes to
// the remembered language, else the browser's, else the default; the identity provider's return address stays as it is.
const LANG_KEY = 'dsp.portal.lang'
enablePathLanguage(() => getLanguageConfig().languages.map((l) => l.code))
const start = splitLanguage(window.location.pathname)
const startLang = start.lang ?? preferredLanguage(LANG_KEY)
if (!start.lang && !isUnprefixed(start.path)) {
  window.history.replaceState(window.history.state, '', localePath(start.path + window.location.search + window.location.hash, startLang))
}
initI18n({ namespace: 'portal', locales: { ar, en }, storageKey: LANG_KEY, language: startLang })

// Switching language rewrites the prefix in place (same page, same history entry); back/forward to an address in
// another language switches to it.
i18n.on('languageChanged', (lang) => {
  const here = splitLanguage(window.location.pathname)
  if (here.lang && here.lang !== lang) {
    window.history.replaceState(window.history.state, '', localePath(here.path + window.location.search + window.location.hash, lang))
  }
})
window.addEventListener('popstate', () => {
  const { lang } = splitLanguage(window.location.pathname)
  if (lang && lang !== i18n.language) void i18n.changeLanguage(lang)
})
initDisplaySettings({ dark: false }) // the portal has no dark appearance

// AEGOV React wrappers register their own custom elements on first render (per @aegov/designsystem-react).
const userManager =
  config.authMode === 'dev'
    ? null // development sign-in: no identity provider traffic
    : createUserManager({
        authority: config.oidcAuthority,
        clientId: config.oidcClientId,
        scope: config.oidcScope,
        loadUserInfo: true,
        extraQueryParams: { acr_values: config.oidcAcrValues },
      })

// Data router (one splat route; the app keeps its declarative <Routes>): enables React Router view
// transitions (AEGOV links navigate with { viewTransition: true }) and scroll restoration. It runs on a stand-in
// window that hides the language prefix (packages/shared/src/routing/pathLanguage.ts).
const router = createBrowserRouter([
  {
    path: '*',
    errorElement: <RouteError />,
    element: (
      <AppAuthProvider userManager={userManager} devStorageKey={DEV_TOKEN_KEY}>
        <AppProviders>
          <App />
        </AppProviders>
      </AppAuthProvider>
    ),
  },
], { window: languageWindow() })

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <RouterProvider router={router} />
  </StrictMode>,
)
