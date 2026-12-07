import { useLocale, type ApplicationPaymentStatus, type ApplicationStatus, type HumanTask, type L, type PaymentStatus, type VersionState } from '@/shared'
import {
  ArchiveIcon,
  ArrowUUpLeftIcon,
  CheckCircleIcon,
  CircleDashedIcon,
  ClockIcon,
  CreditCardIcon,
  HandGrabbingIcon,
  HourglassMediumIcon,
  MinusCircleIcon,
  PaperPlaneTiltIcon,
  PencilSimpleLineIcon,
  ProhibitIcon,
  WarningCircleIcon,
  XCircleIcon,
  type Icon,
} from '@phosphor-icons/react'
import { Badge } from '@/components/ui/badge'
import { cn } from '@/lib/utils'

export type Tone = 'techblue' | 'gold' | 'seablue' | 'purple' | 'green' | 'red' | 'slate' | 'camel'

const statusTone: Record<ApplicationStatus, Tone> = {
  Submitted: 'techblue',
  PendingPayment: 'gold',
  UnderReview: 'seablue',
  ReturnedForCorrection: 'purple',
  Approved: 'green',
  Rejected: 'red',
  Cancelled: 'slate',
}
const paymentTone: Record<ApplicationPaymentStatus | PaymentStatus, Tone> = { NotRequired: 'slate', Pending: 'gold', Paid: 'green', Failed: 'red' }
const taskTone: Record<HumanTask['status'], Tone> = { Open: 'techblue', Claimed: 'gold', Completed: 'green', Cancelled: 'slate' }
const versionTone: Record<VersionState, Tone> = { Draft: 'gold', Published: 'green', Retired: 'slate' }

const statusIcon: Record<ApplicationStatus, Icon> = {
  Submitted: PaperPlaneTiltIcon,
  PendingPayment: CreditCardIcon,
  UnderReview: HourglassMediumIcon,
  ReturnedForCorrection: ArrowUUpLeftIcon,
  Approved: CheckCircleIcon,
  Rejected: XCircleIcon,
  Cancelled: ProhibitIcon,
}
const paymentIcon: Record<ApplicationPaymentStatus | PaymentStatus, Icon> = { NotRequired: MinusCircleIcon, Pending: ClockIcon, Paid: CheckCircleIcon, Failed: WarningCircleIcon }
const taskIcon: Record<HumanTask['status'], Icon> = { Open: CircleDashedIcon, Claimed: HandGrabbingIcon, Completed: CheckCircleIcon, Cancelled: ProhibitIcon }
const versionIcon: Record<VersionState, Icon> = { Draft: PencilSimpleLineIcon, Published: CheckCircleIcon, Retired: ArchiveIcon }

/** Badge with a decorative status icon and the status text (status is never conveyed by colour alone). */
export function ToneBadge({ tone, icon: StatusIcon, label, mirror }: { tone: Tone; icon?: Icon; label: string; mirror?: boolean }) {
  return (
    <Badge variant={tone}>
      {StatusIcon && <StatusIcon weight="bold" className={cn(mirror && 'rtl:-scale-x-100')} aria-hidden="true" />}
      {label}
    </Badge>
  )
}


/** Application status: text + colour (never colour alone). */
/** The stage's tone and icon; the text is the process's own name for the status when it has one (`name`). */
export function StatusBadge({ status, name }: { status: ApplicationStatus; name?: L | null }) {
  const { t, l } = useLocale()
  return <ToneBadge tone={statusTone[status] ?? 'slate'} icon={statusIcon[status]} mirror={status === 'ReturnedForCorrection'} label={(name && l(name)) || t(`status.${status}`, { defaultValue: status })} />
}

export function PaymentStatusBadge({ status }: { status: ApplicationPaymentStatus | PaymentStatus }) {
  const { t } = useLocale()
  return <ToneBadge tone={paymentTone[status] ?? 'slate'} icon={paymentIcon[status]} label={t(`paymentStatus.${status}`, { defaultValue: status })} />
}

export function TaskStatusBadge({ status }: { status: HumanTask['status'] }) {
  const { t } = useLocale()
  return <ToneBadge tone={taskTone[status] ?? 'slate'} icon={taskIcon[status]} label={t(`tasks.taskStatus.${status}`, { defaultValue: status })} />
}

export function VersionStateBadge({ state }: { state: VersionState }) {
  const { t } = useLocale()
  return <ToneBadge tone={versionTone[state] ?? 'slate'} icon={versionIcon[state]} label={t(`editor.state.${state}`, { defaultValue: state })} />
}
