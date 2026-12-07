import { ApiError, accessApi, useAsync, useLocale } from '@/shared'
import { HouseIcon, LockKeyIcon, SignOutIcon } from '@phosphor-icons/react'
import { useAuth } from 'react-oidc-context'
import { Link, useLocation } from 'react-router'
import { useEffect, useMemo, type ReactNode } from 'react'
import { ShellFallback } from '@/layout/ShellFallback'
import { EmptyState, Page } from '@/components/app/Page'
import { Button } from '@/components/ui/button'
import { clearAccessCache, readAccessCache, writeAccessCache } from './accessCache'
import { AccessContext, useAccess, type AccessValue } from './useAccess'
import { useSignOut } from './useSignOut'

/**
 * GET /api/access/me with stale-while-revalidate: the last result for this user (sessionStorage) renders the shell at
 * once and the fresh one replaces it when it arrives (nav and route guards follow). First load: the real shell with
 * skeletons. Failure without a cached profile: error state with Retry / Sign out; 401: sign in again.
 */
export function AccessProvider({ children }: { children: ReactNode }) {
  const auth = useAuth()
  const sub = auth.user?.profile.sub
  const cached = useMemo(() => readAccessCache(sub), [sub])
  const { data, error, reload } = useAsync((signal) => accessApi.me(signal), `access-me:${sub ?? ''}`)

  useEffect(() => {
    if (data && sub) writeAccessCache(sub, data)
  }, [data, sub])

  const unauthorized = error instanceof ApiError && error.status === 401
  useEffect(() => {
    if (!unauthorized) return
    clearAccessCache()
    const returnTo = window.location.pathname + window.location.search
    void auth.removeUser().then(() => auth.signinRedirect({ state: { returnTo } }))
  }, [unauthorized, auth])

  const me = data ?? cached
  const value = useMemo<AccessValue | null>(() => {
    if (!me) return null
    const set = new Set(me.permissions)
    return { me, has: (p) => set.has(p), hasAny: (...ps) => ps.some((p) => set.has(p)) }
  }, [me])

  if (!value) return <ShellFallback error={error && !unauthorized ? error : undefined} onRetry={reload} />
  return <AccessContext.Provider value={value}>{children}</AccessContext.Provider>
}

/** Route/section guard: renders children only when the user has one of the permissions. */
export function RequirePermission({ anyOf, children }: { anyOf: string[]; children: ReactNode }) {
  const { hasAny, me } = useAccess()
  const { t } = useLocale()
  const { pathname } = useLocation()
  const signOut = useSignOut()
  if (!hasAny(...anyOf)) {
    // No permissions at all: the only useful action is to sign out (e.g. to switch account); otherwise go back home.
    const nothing = me.permissions.length === 0
    return (
      <Page>
        <h1 className="sr-only">{t('access.forbidden')}</h1>
        <EmptyState
          icon={LockKeyIcon}
          title={t('access.forbidden')}
          description={t('access.forbiddenText')}
          className="py-16"
          action={
            nothing ? (
              <Button variant="outline" onClick={signOut}>
                <SignOutIcon className="rtl:-scale-x-100" aria-hidden="true" />
                {t('auth.logout')}
              </Button>
            ) : pathname !== '/' ? (
              <Button variant="outline" asChild>
                <Link to="/">
                  <HouseIcon aria-hidden="true" />
                  {t('common.goHome')}
                </Link>
              </Button>
            ) : undefined
          }
        />
      </Page>
    )
  }
  return <>{children}</>
}
