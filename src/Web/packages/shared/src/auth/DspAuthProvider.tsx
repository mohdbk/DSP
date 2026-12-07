import type { UserManager } from 'oidc-client-ts'
import type { ReactNode } from 'react'
import { AuthProvider } from 'react-oidc-context'
import { CALLBACK_PATH } from './oidc'

/** react-oidc-context provider that only processes the authorization response on /auth/callback. */
export function DspAuthProvider({ userManager, children }: { userManager: UserManager; children: ReactNode }) {
  const isCallback = window.location.pathname === CALLBACK_PATH
  return (
    <AuthProvider
      userManager={userManager}
      skipSigninCallback={!isCallback}
      onSigninCallback={() => window.history.replaceState(window.history.state, '', CALLBACK_PATH)}
    >
      {children}
    </AuthProvider>
  )
}
