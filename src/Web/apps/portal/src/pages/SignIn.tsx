import { AegovButton } from '@aegov/designsystem-react'
import { useAuthMode, useLocale, type SigninState } from '@dsp/shared'
import { FingerprintIcon, PageContainer, PageHeader, Surface } from '@dsp/ui'
import { useAuth } from 'react-oidc-context'
import { Navigate, useSearchParams } from 'react-router'

/** Only same-site paths, never the sign-in pages themselves (no open redirects, no loops). */
export function safeReturnTo(value: string | null): string {
  return value && value.startsWith('/') && !value.startsWith('//') && !value.startsWith('/sign-in') && !value.startsWith('/dev/sign-in') ? value : '/'
}

/**
 * The sign-in page the header's "Sign in" link opens. Production: the "Sign in with UAE PASS" button, with room
 * for it and its explanation. Development: forwards to the test-persona picker, keeping the return address.
 */
export default function SignIn() {
  const { t } = useLocale()
  const auth = useAuth()
  const mode = useAuthMode()
  const [params] = useSearchParams()
  const returnTo = safeReturnTo(params.get('returnTo'))

  if (auth.isAuthenticated) return <Navigate to={returnTo} replace />
  if (mode === 'dev') return <Navigate to={`/dev/sign-in?returnTo=${encodeURIComponent(returnTo)}`} replace />

  return (
    <main id="main-content" className="pb-20">
      <PageContainer className="pt-10">
        <PageHeader title={t('signIn.pageTitle')} lead={t('signIn.pageLead')} />
        <div className="max-w-md">
          <Surface className="flex flex-col items-center gap-4 text-center">
            {/* Placeholder mark: replace with the official UAE PASS button artwork (docs.uaepass.ae, Button Assets). */}
            <AegovButton
              variant="neutral-max"
              size="lg"
              isLoading={auth.isLoading || !!auth.activeNavigator}
              onAegovButtonClick={() => void auth.signinRedirect({ state: { returnTo } satisfies SigninState })}
            >
              <FingerprintIcon className="size-6" />
              {t('signIn.uaePass')}
            </AegovButton>
            <p className="text-aeblack-600">{t('signIn.uaePassNote')}</p>
          </Surface>
        </div>
      </PageContainer>
    </main>
  )
}
