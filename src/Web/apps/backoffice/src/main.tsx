import { AppAuthProvider, createUserManager, initDisplaySettings, initI18n, loadCurrencyConfig, loadLanguageConfig } from '@/shared'
import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { createBrowserRouter, RouterProvider } from 'react-router'
import ar from '../../../locales/backoffice/ar.json'
import en from '../../../locales/backoffice/en.json'
import App from './App'
import { config } from './config'
import { DEV_TOKEN_KEY } from './devPersonas'
import './index.css'

// Languages from GET /api/localization/languages; bundled strings are the fallback for the Localization service.
await Promise.all([loadLanguageConfig(), loadCurrencyConfig()])
initI18n({ namespace: 'backoffice', locales: { ar, en }, storageKey: 'dsp.backoffice.lang', titleKey: 'app.name' })
// Light/dark preference (class "dark" on <html>), shared with the user menu's theme switch.
initDisplaySettings()

// AD FS: Authorization Code + PKCE; `resource` selects the API audience when configured.
const userManager =
  config.authMode === 'dev'
    ? null // development sign-in: no identity provider traffic
    : createUserManager({
        authority: config.oidcAuthority,
        clientId: config.oidcClientId,
        scope: config.oidcScope,
        extraQueryParams: { resource: config.oidcResource },
      })

// A data router (one catch-all route; <App> keeps its own <Routes>) so editors can block navigation with unsaved changes.
const router = createBrowserRouter([
  {
    path: '*',
    element: (
      <AppAuthProvider userManager={userManager} devStorageKey={DEV_TOKEN_KEY}>
        <App />
      </AppAuthProvider>
    ),
  },
])

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <RouterProvider router={router} />
  </StrictMode>,
)
