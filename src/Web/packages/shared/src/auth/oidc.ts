import { UserManager, WebStorageStateStore, type User } from 'oidc-client-ts'
import { configureApi } from '../api/client'

export const CALLBACK_PATH = '/auth/callback'

export interface OidcOptions {
  authority: string
  clientId: string
  scope: string
  /** Extra authorize-request parameters (e.g. acr_values for IdentityServer, resource for AD FS). Empty values are dropped. */
  extraQueryParams?: Record<string, string | undefined>
  /** Load claims from the userinfo endpoint. */
  loadUserInfo?: boolean
}

/** Shape of the state round-tripped through the authorize request. */
export interface SigninState {
  returnTo?: string
}

/**
 * Creates the app's UserManager (Authorization Code + PKCE, session storage)
 * and wires its access token into the shared API client.
 */
export function createUserManager(options: OidcOptions): UserManager {
  const origin = window.location.origin
  const extra = Object.fromEntries(Object.entries(options.extraQueryParams ?? {}).filter(([, v]) => !!v)) as Record<string, string>
  const userManager = new UserManager({
    authority: options.authority,
    client_id: options.clientId,
    redirect_uri: origin + CALLBACK_PATH,
    post_logout_redirect_uri: origin,
    response_type: 'code',
    scope: options.scope,
    loadUserInfo: options.loadUserInfo ?? false,
    automaticSilentRenew: true,
    userStore: new WebStorageStateStore({ store: window.sessionStorage }),
    extraQueryParams: Object.keys(extra).length ? extra : undefined,
  })
  configureApi({
    getAccessToken: async () => {
      const user = await userManager.getUser()
      return user && !user.expired ? user.access_token : null
    },
  })
  return userManager
}

/** First non-empty string claim among `names`. */
export function getClaim(user: User | null | undefined, ...names: string[]): string | undefined {
  const profile = user?.profile as Record<string, unknown> | undefined
  if (!profile) return undefined
  for (const name of names) {
    const value = profile[name]
    if (typeof value === 'string' && value.trim()) return value.trim()
    if (typeof value === 'number') return String(value)
  }
  return undefined
}

/** Claim values as an array (claim may be a string or string[]). */
export function getClaimValues(user: User | null | undefined, name: string): string[] {
  const value = (user?.profile as Record<string, unknown> | undefined)?.[name]
  if (Array.isArray(value)) return value.filter((v): v is string => typeof v === 'string')
  if (typeof value === 'string' && value) return [value]
  return []
}

/** Masks an Emirates ID as 784-XXXX-XXXXXXX-N (country prefix and check digit visible). */
export function maskEmiratesId(raw: string | undefined | null): string | undefined {
  if (!raw) return undefined
  const digits = raw.replace(/\D/g, '')
  if (digits.length !== 15) return 'XXX-XXXX-XXXXXXX-X'
  return `${digits.slice(0, 3)}-XXXX-XXXXXXX-${digits.slice(14)}`
}

/** Formats a full Emirates ID as 784-YYYY-NNNNNNN-C (for staff views). */
export function formatEmiratesId(raw: string | undefined | null): string | undefined {
  if (!raw) return undefined
  const d = raw.replace(/\D/g, '')
  return d.length === 15 ? `${d.slice(0, 3)}-${d.slice(3, 7)}-${d.slice(7, 14)}-${d.slice(14)}` : raw
}

/** Display name for the UI language: fullname{lang} (IdentityServer, e.g. fullnamear/fullnameen), then name, preferred_username, unique_name, upn, sub. */
export function displayName(user: User | null | undefined, lang: string): string {
  return getClaim(user, `fullname${lang}`, 'name', 'preferred_username', 'unique_name', 'upn', 'fullnameen', 'sub') ?? ''
}
