import { devSignIn, useLocale, type DevPersona, type SigninState } from '@/shared'
import { SignInIcon, TranslateIcon, UserCircleIcon, WarningCircleIcon } from '@phosphor-icons/react'
import { useEffect, useRef, useState, type ReactNode } from 'react'
import { useAuth } from 'react-oidc-context'
import { useLocation, useNavigate, useSearchParams } from 'react-router'
import { BrandMark } from '@/layout/BrandMark'
import { Spinner } from '@/components/app/Spinner'
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'

/** Full-screen centred status (signing in, redirecting, loading the profile). */
export function FullScreenStatus({ label, children }: { label: string; children?: ReactNode }) {
  return (
    <main id="main-content" className="flex min-h-svh flex-col items-center justify-center gap-4 p-6 text-center">
      <BrandMark className="h-12" />
      <p role="status" className="flex items-center gap-2 text-sm text-muted-foreground">
        <Spinner />
        {label}
      </p>
      {children}
    </main>
  )
}

function AuthError({ message, onRetry }: { message: string; onRetry: () => void }) {
  const { t } = useLocale()
  return (
    <main id="main-content" className="flex min-h-svh items-center justify-center p-6">
      <Alert variant="destructive" className="max-w-lg">
        <WarningCircleIcon aria-hidden="true" />
        <AlertTitle>{t('auth.error')}</AlertTitle>
        <AlertDescription>
          <p>{message}</p>
          <Button className="mt-3" onClick={onRetry}>
            {t('auth.tryAgain')}
          </Button>
        </AlertDescription>
      </Alert>
    </main>
  )
}

/** Gate for authenticated routes: sends the user to sign-in when there is no session. */
export function RequireAuth({ children }: { children: ReactNode }) {
  const auth = useAuth()
  const { t } = useLocale()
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

  if (auth.error) return <AuthError message={auth.error.message} onRetry={() => void auth.signinRedirect({ state: { returnTo } satisfies SigninState })} />
  if (!auth.isAuthenticated) return <FullScreenStatus label={auth.isLoading ? t('common.loading') : t('auth.redirecting')} />
  return <>{children}</>
}

const safeReturnTo = (value: string | null | undefined) => (value && value.startsWith('/') && !value.startsWith('//') && !value.startsWith('/dev/sign-in') ? value : '/')

/** /auth/callback: the AuthProvider exchanges the code; this routes back to where the user started. */
export function AuthCallback() {
  const auth = useAuth()
  const navigate = useNavigate()
  const { t } = useLocale()
  useEffect(() => {
    if (!auth.isLoading && auth.isAuthenticated) navigate(safeReturnTo((auth.user?.state as SigninState | undefined)?.returnTo), { replace: true })
  }, [auth.isLoading, auth.isAuthenticated, auth.user, navigate])
  if (auth.error) return <AuthError message={auth.error.message} onRetry={() => void auth.signinRedirect()} />
  if (!auth.isLoading && !auth.isAuthenticated) {
    return (
      <FullScreenStatus label={t('auth.error')}>
        <Button onClick={() => navigate('/', { replace: true })}>{t('common.goHome')}</Button>
      </FullScreenStatus>
    )
  }
  return <FullScreenStatus label={t('auth.signingIn')} />
}

/** Persona picker for development sign-in (VITE_AUTH_MODE=dev). */
export function DevSignIn({ personas, storageKey }: { personas: DevPersona[]; storageKey: string }) {
  const { t, l, lang, toggleLanguage } = useLocale()
  const navigate = useNavigate()
  const [params] = useSearchParams()
  const [busy, setBusy] = useState<string>()
  const [error, setError] = useState<string>()

  const signIn = async (p: DevPersona) => {
    setBusy(p.id)
    setError(undefined)
    try {
      await devSignIn(storageKey, p.body)
      navigate(safeReturnTo(params.get('returnTo')), { replace: true })
    } catch (err) {
      setError((err as Error).message)
      setBusy(undefined)
    }
  }

  return (
    <main id="main-content" className="flex min-h-svh flex-col items-center justify-center gap-6 bg-muted/40 p-4 sm:p-6">
      <Card className="w-full max-w-lg">
        <CardHeader className="gap-4">
          <div className="flex items-start justify-between gap-3">
            <BrandMark className="h-14" />
            <Button variant="ghost" size="sm" lang={lang === 'ar' ? 'en' : 'ar'} aria-label={t('lang.switchLabel')} onClick={toggleLanguage}>
              <TranslateIcon aria-hidden="true" />
              {t('lang.switchTo')}
            </Button>
          </div>
          <div className="space-y-1 border-t pt-4">
            <p className="text-sm font-medium text-muted-foreground">
              {t('app.brand')} · {t('app.brandSub')}
            </p>
            <CardTitle className="text-xl">
              <h1>{t('devAuth.title')}</h1>
            </CardTitle>
          </div>
          <CardDescription>{t('devAuth.lead')}</CardDescription>
        </CardHeader>
        <CardContent className="flex flex-col gap-3">
          {error && (
            <Alert variant="destructive">
              <WarningCircleIcon aria-hidden="true" />
              <AlertTitle>{t('devAuth.failed')}</AlertTitle>
              <AlertDescription>{error}</AlertDescription>
            </Alert>
          )}
          <ul className="flex flex-col gap-3">
            {personas.map((p) => (
              <li key={p.id} className="flex flex-wrap items-center gap-3 rounded-lg border p-4 transition-colors hover:border-primary/40 hover:bg-brand-soft/40">
                <UserCircleIcon weight="duotone" className="size-9 shrink-0 text-primary" aria-hidden="true" />
                <div className="min-w-0 flex-1">
                  <p className="font-medium">{l(p.label)}</p>
                  <p className="text-xs text-muted-foreground">{l(p.description)}</p>
                </div>
                <Button variant="outline" size="sm" disabled={!!busy} aria-label={t('devAuth.signInAs', { name: l(p.label) })} onClick={() => void signIn(p)}>
                  {busy === p.id ? <Spinner /> : <SignInIcon className="rtl:-scale-x-100" aria-hidden="true" />}
                  {t('auth.login')}
                </Button>
              </li>
            ))}
          </ul>
        </CardContent>
      </Card>
    </main>
  )
}
