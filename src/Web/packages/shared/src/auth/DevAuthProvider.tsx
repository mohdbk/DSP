import { useMemo, useSyncExternalStore, type ReactNode } from 'react'
import { AuthContext, type AuthContextProps } from 'react-oidc-context'
import { useNavigate } from 'react-router'
import { configureApi } from '../api/client'
import { DEV_SIGN_IN_PATH, readToken, subscribeToken, toUser, writeToken } from './devAuthCore'
import { appPath } from '../routing/pathLanguage'
import type { SigninState } from './oidc'

/**
 * Development sign-in (VITE_AUTH_MODE=dev): supplies react-oidc-context's AuthContext with a token
 * from POST /dev/token, so pages keep using `useAuth()` unchanged. Must be rendered inside the router.
 */
export function DevAuthProvider({ storageKey, children }: { storageKey: string; children: ReactNode }) {
  const navigate = useNavigate()
  const token = useSyncExternalStore(subscribeToken, () => readToken(storageKey))
  const value = useMemo(() => {
    const user = token ? toUser(token) : null
    configureApi({ getAccessToken: async () => (user ? token : null) })
    const signin = async (args?: { state?: unknown }) => {
      const returnTo = (args?.state as SigninState | undefined)?.returnTo ?? appPath() + window.location.search
      navigate(`${DEV_SIGN_IN_PATH}?returnTo=${encodeURIComponent(returnTo)}`)
    }
    const signout = async () => {
      writeToken(storageKey, null)
      navigate('/')
    }
    const noop = async () => undefined
    return {
      user,
      isAuthenticated: !!user,
      isLoading: false,
      activeNavigator: undefined,
      error: undefined,
      settings: {},
      events: { addUserLoaded: () => () => undefined },
      signinRedirect: signin,
      signinPopup: signin,
      signinSilent: async () => user,
      signinResourceOwnerCredentials: async () => user,
      signoutRedirect: signout,
      signoutPopup: signout,
      signoutSilent: signout,
      removeUser: async () => writeToken(storageKey, null),
      clearStaleState: noop,
      querySessionStatus: async () => null,
      revokeTokens: noop,
      startSilentRenew: () => undefined,
      stopSilentRenew: () => undefined,
    } as unknown as AuthContextProps
  }, [token, storageKey, navigate])
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}
