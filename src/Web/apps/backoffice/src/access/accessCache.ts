import type { AccessMe } from '@/shared'

/**
 * Last GET /api/access/me result per signed-in user (sessionStorage, tab-scoped): the shell renders immediately with it
 * and refreshes in the background (stale-while-revalidate). Permissions are re-checked by the API on every call, so
 * the cache only decides what the UI shows first.
 */
const KEY = 'dsp.backoffice.access'

interface Entry {
  sub: string
  me: AccessMe
}

export function readAccessCache(sub: string | undefined): AccessMe | undefined {
  if (!sub) return undefined
  try {
    const raw = window.sessionStorage.getItem(KEY)
    if (!raw) return undefined
    const entry = JSON.parse(raw) as Entry
    if (entry.sub === sub && entry.me && Array.isArray(entry.me.permissions)) return entry.me
    window.sessionStorage.removeItem(KEY) // another user signed in on this tab
  } catch {
    // ignore unreadable or blocked storage
  }
  return undefined
}

export function writeAccessCache(sub: string, me: AccessMe) {
  try {
    window.sessionStorage.setItem(KEY, JSON.stringify({ sub, me } satisfies Entry))
  } catch {
    // ignore
  }
}

export function clearAccessCache() {
  try {
    window.sessionStorage.removeItem(KEY)
  } catch {
    // ignore
  }
}
