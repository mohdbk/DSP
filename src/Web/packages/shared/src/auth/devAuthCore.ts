import type { User } from 'oidc-client-ts'

export type AuthMode = 'oidc' | 'dev'

export const DEV_SIGN_IN_PATH = '/dev/sign-in'

interface DevTokenResponse {
  access_token: string
  token_type: string
  expires_in: number
}

/** Decodes a JWT payload (no signature verification - development only). */
export function decodeJwtPayload(token: string): Record<string, unknown> {
  try {
    const part = token.split('.')[1] ?? ''
    const b64 = part.replace(/-/g, '+').replace(/_/g, '/').padEnd(Math.ceil(part.length / 4) * 4, '=')
    const bytes = Uint8Array.from(atob(b64), (c) => c.charCodeAt(0))
    return JSON.parse(new TextDecoder().decode(bytes)) as Record<string, unknown>
  } catch {
    return {}
  }
}

const listeners = new Set<() => void>()

export function readToken(storageKey: string): string | null {
  try {
    return window.sessionStorage.getItem(storageKey)
  } catch {
    return null
  }
}

/** Store the dev token (or clear it with null) and notify the provider. */
export function writeToken(storageKey: string, token: string | null) {
  try {
    if (token) window.sessionStorage.setItem(storageKey, token)
    else window.sessionStorage.removeItem(storageKey)
  } catch {
    // storage unavailable
  }
  listeners.forEach((l) => l())
}

export function subscribeToken(listener: () => void) {
  listeners.add(listener)
  return () => {
    listeners.delete(listener)
  }
}

/** Builds an oidc-client-ts-like User from a dev token, normalising profile claims used by the apps. */
export function toUser(token: string): User | null {
  const claims = decodeJwtPayload(token)
  const exp = typeof claims.exp === 'number' ? claims.exp : undefined
  const expired = exp !== undefined && exp * 1000 <= Date.now()
  if (expired) return null
  const pick = (...keys: string[]) => keys.map((k) => claims[k]).find((v) => typeof v === 'string' && v) as string | undefined
  const profile = {
    ...claims,
    sub: pick('sub') ?? '',
    name: pick('name', 'unique_name', 'upn'),
    fullnameen: pick('fullnameen', 'name'),
    fullnamear: pick('fullnamear', 'nameAr', 'name_ar'),
    EmiratesId: pick('EmiratesId', 'emirates_id', 'emiratesId'),
  }
  return { access_token: token, token_type: 'Bearer', profile, expired: false, expires_at: exp, state: undefined, scopes: [] } as unknown as User
}

/** POST /dev/token (proxied to the gateway) and store the token for this app. */
export async function devSignIn(storageKey: string, body: Record<string, unknown>): Promise<void> {
  const res = await fetch('/dev/token', { method: 'POST', headers: { 'Content-Type': 'application/json', Accept: 'application/json' }, body: JSON.stringify(body) })
  if (!res.ok) throw new Error(`POST /dev/token failed: ${res.status} ${res.statusText}`)
  const data = (await res.json()) as DevTokenResponse
  writeToken(storageKey, data.access_token)
}
