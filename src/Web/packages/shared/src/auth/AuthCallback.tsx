import { AegovButton, AegovCallout } from '@aegov/designsystem-react'
import { LoadingState, PageContainer } from '@dsp/ui'
import { useEffect } from 'react'
import { useTranslation } from 'react-i18next'
import { useAuth } from 'react-oidc-context'
import { useNavigate } from 'react-router'
import type { SigninState } from './oidc'

function safeReturnTo(value: string | undefined): string {
  return value && value.startsWith('/') && !value.startsWith('//') ? value : '/'
}

/** /auth/callback: the AuthProvider exchanges the code; this routes back to where the user started. */
export function AuthCallback() {
  const auth = useAuth()
  const navigate = useNavigate()
  const { t } = useTranslation()

  useEffect(() => {
    if (!auth.isLoading && auth.isAuthenticated) navigate(safeReturnTo((auth.user?.state as SigninState | undefined)?.returnTo), { replace: true })
  }, [auth.isLoading, auth.isAuthenticated, auth.user, navigate])

  if (auth.error) {
    return (
      <PageContainer as="main" id="main-content" className="py-10 lg:py-14">
        <AegovCallout variant="error" className="block" role="alert">
          <p className="font-semibold">{t('auth.error')}</p>
          <p>{auth.error.message}</p>
          <div slot="actions">
            <AegovButton onAegovButtonClick={() => void auth.signinRedirect()}>{t('auth.tryAgain')}</AegovButton>
          </div>
        </AegovCallout>
      </PageContainer>
    )
  }
  if (!auth.isLoading && !auth.isAuthenticated) {
    return (
      <PageContainer as="main" id="main-content" className="py-10 lg:py-14">
        <AegovButton onAegovButtonClick={() => navigate('/', { replace: true })}>{t('common.goHome')}</AegovButton>
      </PageContainer>
    )
  }
  return <LoadingState label={t('auth.signingIn')} />
}
