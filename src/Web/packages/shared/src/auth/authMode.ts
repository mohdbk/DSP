import { createContext, useContext } from 'react'
import type { AuthMode } from './devAuthCore'

export const AuthModeContext = createContext<AuthMode>('oidc')

/** 'dev' when the app runs with VITE_AUTH_MODE=dev (development sign-in). */
export function useAuthMode(): AuthMode {
  return useContext(AuthModeContext)
}
