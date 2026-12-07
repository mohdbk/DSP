import type { UserManager } from 'oidc-client-ts'
import type { ReactNode } from 'react'
import { AuthModeContext } from './authMode'
import { DevAuthProvider } from './DevAuthProvider'
import { DspAuthProvider } from './DspAuthProvider'

/**
 * Auth for an app: OIDC (react-oidc-context + oidc-client-ts) or, with no UserManager,
 * development sign-in. Pages use `useAuth()` either way.
 */
export function AppAuthProvider({ userManager, devStorageKey, children }: { userManager: UserManager | null; devStorageKey: string; children: ReactNode }) {
  return (
    <AuthModeContext.Provider value={userManager ? 'oidc' : 'dev'}>
      {userManager ? <DspAuthProvider userManager={userManager}>{children}</DspAuthProvider> : <DevAuthProvider storageKey={devStorageKey}>{children}</DevAuthProvider>}
    </AuthModeContext.Provider>
  )
}
