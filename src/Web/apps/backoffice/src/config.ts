const env = import.meta.env

/** Build-time configuration (VITE_* variables). */
export const config = {
  /** 'oidc' (default) or 'dev' (development sign-in via POST /dev/token, no identity provider). */
  authMode: (env.VITE_AUTH_MODE === 'dev' ? 'dev' : 'oidc') as 'oidc' | 'dev',
  /** AD FS authority (placeholder). */
  oidcAuthority: env.VITE_OIDC_AUTHORITY || 'https://adfs.moec.gov.ae/adfs',
  /** AD FS application group client id (placeholder). */
  oidcClientId: env.VITE_OIDC_CLIENT_ID || 'dsp-backoffice',
  oidcScope: env.VITE_OIDC_SCOPE || 'openid profile email',
  /** AD FS `resource` (API audience) sent on the authorize request when set. */
  oidcResource: env.VITE_OIDC_RESOURCE || '',
} as const
