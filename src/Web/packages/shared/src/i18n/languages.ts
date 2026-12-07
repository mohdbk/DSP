import { useSyncExternalStore } from 'react'

export interface LanguageInfo {
  code: string
  nativeName: string
  englishName: string
  dir: 'rtl' | 'ltr'
  isRequired?: boolean
}

/** GET /api/localization/languages - enabled languages, the default, and the languages required for content. */
export interface LanguageConfig {
  default: string
  languages: LanguageInfo[]
  required: string[]
}

/** Used until (or if) the API answers. */
export const FALLBACK_LANGUAGES: LanguageConfig = {
  default: 'ar',
  languages: [
    { code: 'ar', nativeName: 'العربية', englishName: 'Arabic', dir: 'rtl' },
    { code: 'en', nativeName: 'English', englishName: 'English', dir: 'ltr' },
  ],
  required: ['ar', 'en'],
}

let current: LanguageConfig = FALLBACK_LANGUAGES
const listeners = new Set<() => void>()

export function getLanguageConfig(): LanguageConfig {
  return current
}

export function setLanguageConfig(config: LanguageConfig) {
  current = config
  listeners.forEach((l) => l())
}

/** Fetches the enabled languages (public endpoint), falling back after `timeoutMs`. */
export async function loadLanguageConfig(timeoutMs = 3000): Promise<LanguageConfig> {
  const controller = new AbortController()
  const timer = window.setTimeout(() => controller.abort(), timeoutMs)
  try {
    const res = await fetch('/api/localization/languages', { headers: { Accept: 'application/json' }, signal: controller.signal })
    if (!res.ok) throw new Error(String(res.status))
    const config = (await res.json()) as LanguageConfig
    if (!config?.languages?.length) throw new Error('empty')
    setLanguageConfig(config)
  } catch {
    // keep the fallback
  } finally {
    window.clearTimeout(timer)
  }
  return current
}

export function useLanguageConfig(): LanguageConfig {
  return useSyncExternalStore(
    (cb) => {
      listeners.add(cb)
      return () => listeners.delete(cb)
    },
    () => current,
  )
}

export function dirOf(code: string): 'rtl' | 'ltr' {
  return current.languages.find((l) => l.code === code)?.dir ?? 'ltr'
}
