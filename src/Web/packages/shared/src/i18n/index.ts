import i18n from 'i18next'
import { initReactI18next } from 'react-i18next'
import sharedAr from '../../../../locales/shared/ar.json'
import sharedEn from '../../../../locales/shared/en.json'
import { dirOf, getLanguageConfig } from './languages'
import { cachedResources, fetchResources, unflatten } from './runtimeResources'

type Resource = Record<string, unknown>

export const SHARED_NAMESPACE = 'shared'

/** Bundled fallback strings (src/Web/locales/shared/{lang}.json). */
const sharedLocales: Record<string, Resource> = { ar: sharedAr, en: sharedEn }

/** The remembered language (saved on this device when the visitor switches), else the browser's, else the default. */
export function preferredLanguage(storageKey: string): string {
  const { languages, default: def } = getLanguageConfig()
  const codes = languages.map((l) => l.code)
  try {
    const stored = window.localStorage.getItem(storageKey)
    if (stored && codes.includes(stored)) return stored
  } catch {
    // storage unavailable
  }
  const browser = navigator.language?.toLowerCase().split('-')[0]
  return browser && codes.includes(browser) ? browser : def
}

/**
 * i18next for N languages and two namespaces: the app namespace (default) falling back to `shared`.
 * Bundled JSON (src/Web/locales/{namespace}/{lang}.json) is the fallback; strings managed in the
 * Localization service (GET /api/localization/resources/{ns}/{lang}) are merged over it at runtime.
 * Missing keys fall back to the default language, then English. Keeps <html lang dir> in sync.
 * Call after `loadLanguageConfig()`.
 */
export function initI18n(options: { namespace: string; locales: Record<string, Resource>; storageKey: string; titleKey?: string; language?: string }) {
  const config = getLanguageConfig()
  const codes = config.languages.map((l) => l.code)
  const namespaces = [options.namespace, SHARED_NAMESPACE]
  const allLangs = [...new Set([...codes, ...Object.keys(options.locales), 'en'])]
  const resources = Object.fromEntries(
    allLangs.map((code) => [code, { [options.namespace]: { ...options.locales[code] }, [SHARED_NAMESPACE]: { ...sharedLocales[code] } }]),
  )

  const applyToDocument = (lang: string) => {
    const html = document.documentElement
    html.lang = lang
    html.dir = dirOf(lang)
    if (options.titleKey) document.title = i18n.t(options.titleKey)
  }

  /** Merge server strings (cached copy immediately, then the ETag-revalidated network copy). */
  const loadRuntime = (lang: string) => {
    for (const ns of namespaces) {
      const cached = cachedResources(ns, lang)
      if (cached) i18n.addResourceBundle(lang, ns, unflatten(cached), true, true)
      void fetchResources(ns, lang).then((flat) => {
        if (flat) i18n.addResourceBundle(lang, ns, unflatten(flat), true, true)
      })
    }
  }

  void i18n.use(initReactI18next).init({
    resources,
    ns: namespaces,
    defaultNS: options.namespace,
    fallbackNS: SHARED_NAMESPACE,
    lng: options.language ?? preferredLanguage(options.storageKey),
    fallbackLng: [...new Set([config.default, 'en'])],
    supportedLngs: allLangs,
    interpolation: { escapeValue: false },
    react: { bindI18nStore: 'added' },
  })
  applyToDocument(i18n.language)
  loadRuntime(i18n.language)
  if (config.default !== i18n.language) loadRuntime(config.default)

  i18n.on('languageChanged', (lang) => {
    applyToDocument(lang)
    loadRuntime(lang)
    try {
      window.localStorage.setItem(options.storageKey, lang)
    } catch {
      // storage unavailable
    }
  })
  return i18n
}

export { getCurrencyConfig, loadCurrencyConfig, setCurrencyConfig, useCurrencyConfig, type CurrencyConfig, type CurrencyInfo } from './currencies'
export { FALLBACK_LANGUAGES, dirOf, getLanguageConfig, loadLanguageConfig, setLanguageConfig, useLanguageConfig, type LanguageConfig, type LanguageInfo } from './languages'
export { unflatten } from './runtimeResources'
