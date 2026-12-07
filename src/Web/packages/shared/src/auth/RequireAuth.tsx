import { AegovButton, AegovCallout } from '@aegov/designsystem-react'
import { LoadingState, PageContainer } from '@dsp/ui'
import { useEffect, useRef, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { useAuth } from 'react-oidc-context'
import { useLocation } from 'react-router'
import type { SigninState } from './oidc'

/** Gate for authenticated routes: sends the user to sign-in when there is no session. */
export function RequireAuth({ children }: { children: ReactNode }) {
  const auth = useAuth()
  const { t } = useTranslation()
  const location = useLocation()
  const started = useRef(false)
  const returnTo = location.pathname + location.search
  const shouldRedirect = !auth.isLoading && !auth.isAuthenticated && !auth.activeNavigator && !auth.error

  useEffect(() => {
    if (shouldRedirect && !started.current) {
      started.current = true
      void auth.signinRedirect({ state: { returnTo } satisfies SigninState })
    }
  }, [shouldRedirect, auth, returnTo])

  if (auth.error) {
    return (
      <PageContainer as="main" id="main-content" className="py-10 lg:py-14">
        <AegovCallout variant="error" className="block" role="alert">
          <p className="font-semibold">{t('auth.error')}</p>
          <p>{auth.error.message}</p>
          <div slot="actions">
            <AegovButton onAegovButtonClick={() => void auth.signinRedirect({ state: { returnTo } satisfies SigninState })}>{t('auth.tryAgain')}</AegovButton>
          </div>
        </AegovCallout>
      </PageContainer>
    )
  }
  if (!auth.isAuthenticated) return <LoadingState label={auth.isLoading ? t('common.loading') : t('auth.redirecting')} />
  return <>{children}</>
}
