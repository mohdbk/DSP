import { useSyncExternalStore } from 'react'

/** One enabled currency (GET /api/localization/currencies), managed in the back office next to the languages. */
export interface CurrencyInfo {
  code: string
  /** Full name per language ("UAE dirham" / "درهم إماراتي"). */
  names: Record<string, string>
  /** Written beside amounts per language ("AED" / "درهم"); the code where a language has none. */
  units: Record<string, string>
  /** The currency's own sign shown on screen instead of the unit (U+20C3 for the dirham); the unit stays for screen readers. */
  symbol?: string | null
  /** Decimal places for amounts that are not whole. */
  decimals: number
}

export interface CurrencyConfig {
  default: string
  currencies: CurrencyInfo[]
}

/** Used until (or if) the API answers: the code alone, so nothing is invented. */
const EMPTY: CurrencyConfig = { default: '', currencies: [] }

let current: CurrencyConfig = EMPTY
const listeners = new Set<() => void>()

export function getCurrencyConfig(): CurrencyConfig {
  return current
}

export function setCurrencyConfig(config: CurrencyConfig) {
  current = config
  listeners.forEach((l) => l())
}

/** Fetches the enabled currencies (public endpoint); keeps the previous config on failure or after `timeoutMs`. */
export async function loadCurrencyConfig(timeoutMs = 3000): Promise<CurrencyConfig> {
  const controller = new AbortController()
  const timer = window.setTimeout(() => controller.abort(), timeoutMs)
  try {
    const res = await fetch('/api/localization/currencies', { headers: { Accept: 'application/json' }, signal: controller.signal })
    if (!res.ok) throw new Error(String(res.status))
    const config = (await res.json()) as CurrencyConfig
    if (Array.isArray(config?.currencies)) setCurrencyConfig(config)
  } catch {
    // amounts then show their code
  } finally {
    window.clearTimeout(timer)
  }
  return current
}

export function useCurrencyConfig(): CurrencyConfig {
  return useSyncExternalStore(
    (cb) => {
      listeners.add(cb)
      return () => listeners.delete(cb)
    },
    () => current,
  )
}
