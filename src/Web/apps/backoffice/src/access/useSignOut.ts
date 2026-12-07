import { useAuth } from 'react-oidc-context'
import { clearAccessCache } from './accessCache'

/** Sign out and forget the cached permissions of this user. */
export function useSignOut() {
  const auth = useAuth()
  return () => {
    clearAccessCache()
    void auth.signoutRedirect()
  }
}
