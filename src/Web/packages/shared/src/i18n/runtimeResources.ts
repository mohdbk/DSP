/**
 * Runtime UI strings from the Localization service: GET /api/localization/resources/{namespace}/{lang}
 * returns a flat `{ key: text }` map. Responses are cached in localStorage with their ETag and revalidated
 * with If-None-Match (304 = use the cache). Failures fall back silently to the bundled JSON files.
 */
type Flat = Record<string, string>

const cacheKey = (ns: string, lang: string) => `dsp.l10n.${ns}.${lang}`

function readCache(ns: string, lang: string): { etag?: string; data: Flat } | undefined {
  try {
    const raw = window.localStorage.getItem(cacheKey(ns, lang))
    return raw ? (JSON.parse(raw) as { etag?: string; data: Flat }) : undefined
  } catch {
    return undefined
  }
}

function writeCache(ns: string, lang: string, value: { etag?: string; data: Flat }) {
  try {
    window.localStorage.setItem(cacheKey(ns, lang), JSON.stringify(value))
  } catch {
    // storage full / unavailable
  }
}

/** "a.b.c" keys -> nested objects (i18next nested lookup with the default "." separator). */
export function unflatten(flat: Flat): Record<string, unknown> {
  const out: Record<string, unknown> = {}
  for (const [key, value] of Object.entries(flat)) {
    const parts = key.split('.')
    let node = out
    parts.forEach((p, i) => {
      if (i === parts.length - 1) node[p] = value
      else node = (node[p] = typeof node[p] === 'object' && node[p] !== null ? node[p] : {}) as Record<string, unknown>
    })
  }
  return out
}

/** Cached copy first (instant), then the network (ETag-revalidated). Returns null when nothing is available. */
export function cachedResources(ns: string, lang: string): Flat | null {
  return readCache(ns, lang)?.data ?? null
}

export async function fetchResources(ns: string, lang: string, timeoutMs = 4000): Promise<Flat | null> {
  const cached = readCache(ns, lang)
  const controller = new AbortController()
  const timer = window.setTimeout(() => controller.abort(), timeoutMs)
  try {
    const res = await fetch(`/api/localization/resources/${encodeURIComponent(ns)}/${encodeURIComponent(lang)}`, {
      headers: { Accept: 'application/json', ...(cached?.etag ? { 'If-None-Match': cached.etag } : {}) },
      signal: controller.signal,
    })
    if (res.status === 304 && cached) return cached.data
    if (!res.ok) return cached?.data ?? null
    const data = (await res.json()) as Flat
    writeCache(ns, lang, { etag: res.headers.get('ETag') ?? undefined, data })
    return data
  } catch {
    return cached?.data ?? null
  } finally {
    window.clearTimeout(timer)
  }
}
