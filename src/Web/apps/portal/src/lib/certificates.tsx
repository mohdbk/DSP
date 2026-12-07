import { AegovBadge } from '@aegov/designsystem-react'
import { useLocale, type CertificateStatus } from '@dsp/shared'
import { ErrorIcon, HourglassIcon, PauseIcon, ProhibitIcon, SuccessIcon, type IconProps } from '@dsp/ui'
import type { ComponentType } from 'react'

type BadgeVariant = 'aegreen' | 'aered' | 'aegold' | 'purple' | 'slate'

const style: Record<CertificateStatus, { variant: BadgeVariant; Icon: ComponentType<IconProps> }> = {
  Valid: { variant: 'aegreen', Icon: SuccessIcon },
  Suspended: { variant: 'purple', Icon: PauseIcon },
  Expired: { variant: 'aegold', Icon: HourglassIcon },
  Revoked: { variant: 'aered', Icon: ErrorIcon },
  Superseded: { variant: 'slate', Icon: ProhibitIcon },
}

/** Certificate status: icon + text (never colour alone). */
export function CertificateStatusBadge({ status }: { status: CertificateStatus }) {
  const { t } = useLocale()
  const { variant, Icon } = style[status] ?? style.Superseded
  return (
    <AegovBadge key={status} variant={variant}>
      <Icon className="size-3.5" />
      {t(`certificatesX.status.${status}`, { defaultValue: status })}
    </AegovBadge>
  )
}
