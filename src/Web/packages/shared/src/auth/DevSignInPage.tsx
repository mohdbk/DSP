import { AegovButton, AegovCallout } from '@aegov/designsystem-react'
import { IconTile, PageContainer, PageHeader, Surface, UserIcon } from '@dsp/ui'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { useNavigate, useSearchParams } from 'react-router'
import type { L } from '../api/types'
import { useLocale } from '../i18n/useLocale'
import { devSignIn } from './devAuthCore'

export interface DevPersona {
  id: string
  label: L
  description: L
  /** Body for POST /dev/token. */
  body: Record<string, unknown>
}

function safeReturnTo(value: string | null): string {
  return value && value.startsWith('/') && !value.startsWith('//') && !value.startsWith('/dev/sign-in') ? value : '/'
}

/** Persona picker for development sign-in (VITE_AUTH_MODE=dev). */
export function DevSignInPage({ personas, storageKey }: { personas: DevPersona[]; storageKey: string }) {
  const { t } = useTranslation()
  const { l } = useLocale()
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
    <PageContainer as="main" id="main-content" className="py-10 lg:py-14">
      <div className="max-w-3xl">
        <PageHeader title={t('devAuth.title')} lead={t('devAuth.lead')} />
        {error && (
          <AegovCallout variant="error" className="mb-6 block" role="alert">
            <p className="font-semibold">{t('devAuth.failed')}</p>
            <p>{error}</p>
          </AegovCallout>
        )}
        <ul className="stagger-children flex flex-col gap-4">
          {personas.map((p) => (
            <li key={p.id}>
              <Surface className="flex flex-wrap items-center justify-between gap-4">
                <div className="flex min-w-0 items-center gap-4">
                  <IconTile icon={UserIcon} />
                  <div className="min-w-0">
                    <p className="text-lg font-semibold text-aeblack-800">{l(p.label)}</p>
                    <p className="text-sm text-aeblack-600">{l(p.description)}</p>
                  </div>
                </div>
                <AegovButton className="gold-text" appearance="outline" isLoading={busy === p.id} isDisabled={!!busy && busy !== p.id} onAegovButtonClick={() => void signIn(p)}>
                  {t('devAuth.signInAs', { name: l(p.label) })}
                </AegovButton>
              </Surface>
            </li>
          ))}
        </ul>
      </div>
    </PageContainer>
  )
}
