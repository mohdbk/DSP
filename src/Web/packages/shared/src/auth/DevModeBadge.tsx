import { AegovBadge } from '@aegov/designsystem-react'
import { useTranslation } from 'react-i18next'
import { useAuthMode } from './authMode'

/** Visible marker that the app uses development sign-in (no real identity provider). */
export function DevModeBadge({ className }: { className?: string }) {
  const { t } = useTranslation()
  if (useAuthMode() !== 'dev') return null
  return (
    <AegovBadge variant="aered" appearance="solid" size="sm" className={className}>
      {t('devAuth.badge')}
    </AegovBadge>
  )
}
