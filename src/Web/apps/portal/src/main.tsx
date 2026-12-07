import { AppAuthProvider, AppProviders, createUserManager, initDisplaySettings, initI18n, loadCurrencyConfig, loadLanguageConfig } from '@dsp/shared'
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
initI18n({ namespace: 'portal', locales: { ar, en }, storageKey: 'dsp.portal.lang' })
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
// transitions (AEGOV links navigate with { viewTransition: true }) and scroll restoration.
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
])

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <RouterProvider router={router} />
  </StrictMode>,
)
