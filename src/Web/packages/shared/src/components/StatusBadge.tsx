import { AegovBadge } from '@aegov/designsystem-react'
import { CoinsIcon, ErrorIcon, HourglassIcon, ProhibitIcon, ReturnIcon, SearchIcon, SendIcon, SuccessIcon, type IconProps } from '@dsp/ui'
import type { ComponentType } from 'react'
import { useTranslation } from 'react-i18next'
import type { ApplicationPaymentStatus, ApplicationStatus, L, PaymentStatus } from '../api/types'
import { useLocale } from '../i18n/useLocale'

type BadgeVariant = 'techblue' | 'aegold' | 'seablue' | 'purple' | 'aegreen' | 'aered' | 'slate'

const statusStyle: Record<ApplicationStatus, { variant: BadgeVariant; Icon: ComponentType<IconProps> }> = {
  Submitted: { variant: 'techblue', Icon: SendIcon },
  PendingPayment: { variant: 'aegold', Icon: CoinsIcon },
  UnderReview: { variant: 'seablue', Icon: SearchIcon },
  ReturnedForCorrection: { variant: 'purple', Icon: ReturnIcon },
  Approved: { variant: 'aegreen', Icon: SuccessIcon },
  Rejected: { variant: 'aered', Icon: ErrorIcon },
  Cancelled: { variant: 'slate', Icon: ProhibitIcon },
}

const paymentStyle: Record<ApplicationPaymentStatus | PaymentStatus, { variant: BadgeVariant; Icon: ComponentType<IconProps> }> = {
  NotRequired: { variant: 'slate', Icon: ProhibitIcon },
  Pending: { variant: 'aegold', Icon: HourglassIcon },
  Paid: { variant: 'aegreen', Icon: SuccessIcon },
  Failed: { variant: 'aered', Icon: ErrorIcon },
}

/**
 * Application status as an AEGOV badge: icon + text (never colour alone). Keyed by status: the badge relocates
 * its light-DOM children into its own wrapper, so swapping the icon element in place makes React's
 * insertBefore fail; a status change remounts the badge instead.
 */
/** The stage's colour and icon; the text is the process's own name for the status when it has one (`name`). */
export function StatusBadge({ status, name }: { status: ApplicationStatus; name?: L | null }) {
  const { t } = useTranslation()
  const { l } = useLocale()
  const { variant, Icon } = statusStyle[status] ?? { variant: 'slate', Icon: SendIcon }
  return (
    <AegovBadge key={status} variant={variant}>
      <Icon className="size-3.5" />
      {(name && l(name)) || t(`status.${status}`, { defaultValue: status })}
    </AegovBadge>
  )
}

export function PaymentStatusBadge({ status }: { status: ApplicationPaymentStatus | PaymentStatus }) {
  const { t } = useTranslation()
  const { variant, Icon } = paymentStyle[status] ?? { variant: 'slate', Icon: HourglassIcon }
  return (
    <AegovBadge key={status} variant={variant}>
      <Icon className="size-3.5" />
      {t(`paymentStatus.${status}`, { defaultValue: status })}
    </AegovBadge>
  )
}
