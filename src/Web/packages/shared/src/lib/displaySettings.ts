import { useSyncExternalStore } from 'react'

export type ThemePreference = 'light' | 'dark' | 'auto'
export type ContrastPreference = 'standard' | 'high'
export type TextSizePreference = 'base' | 'lg' | 'xl' | 'xxl'
export type MotionPreference = 'auto' | 'reduce'

export interface DisplaySettings {
  theme: ThemePreference
  contrast: ContrastPreference
  textSize: TextSizePreference
  motion: MotionPreference
}

const KEY = 'dsp.display'
const defaults: DisplaySettings = { theme: 'auto', contrast: 'standard', textSize: 'base', motion: 'auto' }
const listeners = new Set<() => void>()

function load(): DisplaySettings {
  try {
    const raw = window.localStorage.getItem(KEY)
    if (raw) return { ...defaults, ...(JSON.parse(raw) as Partial<DisplaySettings>) }
  } catch {
    // ignore
  }
  return defaults
}

let current: DisplaySettings = defaults
/** False in apps without a dark appearance (the portal): the stored theme is ignored and `dark` never set. */
let darkAllowed = true
const darkQuery = typeof window !== 'undefined' ? window.matchMedia('(prefers-color-scheme: dark)') : undefined

function apply() {
  const html = document.documentElement
  const dark = darkAllowed && (current.theme === 'dark' || (current.theme === 'auto' && !!darkQuery?.matches))
  html.classList.toggle('dark', dark)
  const high = current.contrast === 'high'
  if (high) html.dataset.contrast = 'high'
  else delete html.dataset.contrast
  if (current.motion === 'reduce') html.dataset.motion = 'reduce'
  else delete html.dataset.motion
  if (current.textSize === 'base') delete html.dataset.textSize
  else html.dataset.textSize = current.textSize
}

/**
 * Applies stored appearance settings to <html> (class "dark", data-contrast, data-text-size). Call once at startup.
 * `{ dark: false }` turns the dark appearance off entirely for the app (the portal has none).
 */
export function initDisplaySettings(options: { dark?: boolean } = {}) {
  darkAllowed = options.dark !== false
  current = load()
  apply()
  darkQuery?.addEventListener('change', () => {
    if (current.theme === 'auto') apply()
  })
}

export function setDisplaySettings(patch: Partial<DisplaySettings>) {
  current = { ...current, ...patch }
  try {
    window.localStorage.setItem(KEY, JSON.stringify(current))
  } catch {
    // ignore
  }
  apply()
  listeners.forEach((l) => l())
}

export function useDisplaySettings(): [DisplaySettings, (patch: Partial<DisplaySettings>) => void] {
  const value = useSyncExternalStore(
    (cb) => {
      listeners.add(cb)
      return () => listeners.delete(cb)
    },
    () => current,
  )
  return [value, setDisplaySettings]
}
