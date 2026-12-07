const env = import.meta.env

/** Build-time configuration (VITE_* variables). */
export const config = {
  /** 'oidc' (default) or 'dev' (development sign-in via POST /dev/token, no identity provider). */
  authMode: (env.VITE_AUTH_MODE === 'dev' ? 'dev' : 'oidc') as 'oidc' | 'dev',
  oidcAuthority: env.VITE_OIDC_AUTHORITY || 'https://idstaging.moec.gov.ae',
  oidcClientId: env.VITE_OIDC_CLIENT_ID || 'dsp-portal',
  oidcScope: env.VITE_OIDC_SCOPE || 'openid profile email emiratesId dsp-api',
  /** Optional acr_values, e.g. "idp:uaepass" to pick the upstream provider in IdentityServer. */
  oidcAcrValues: env.VITE_OIDC_ACR_VALUES || '',
  /** Where the public catalogue comes from: the gateway (default) or local mock documents (VITE_CATALOG_SOURCE=mock, no backend needed). */
  catalogSource: (env.VITE_CATALOG_SOURCE || 'api') as 'mock' | 'api',
} as const
