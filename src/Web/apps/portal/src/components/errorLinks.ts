import { useLocale } from '@dsp/shared'
import { AccessibilityIcon, PhoneIcon, SquaresIcon, TrayIcon, type ErrorPageLink } from '@dsp/ui'

/** "Pages that might help" on every error page: the catalogue, the citizen's applications, accessibility and contact. */
export function useErrorLinks(): ErrorPageLink[] {
  const { t } = useLocale()
  return [
    { href: '/services', label: t('footer.catalogue'), Icon: SquaresIcon },
    { href: '/applications', label: t('footer.myApplications'), Icon: TrayIcon },
    { href: '/accessibility', label: t('footer.accessibility'), Icon: AccessibilityIcon },
    { href: 'tel:8001222', label: t('footer.contact'), Icon: PhoneIcon },
  ]
}
