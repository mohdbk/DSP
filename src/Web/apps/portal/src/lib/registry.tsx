import { AegovBadge } from '@aegov/designsystem-react'
import { useLocale, type EntityStatus, type RegistryItemStatus } from '@dsp/shared'
import { ErrorIcon, HourglassIcon, PauseIcon, ProhibitIcon, SuccessIcon, type IconProps } from '@dsp/ui'
import type { ComponentType } from 'react'

type BadgeVariant = 'techblue' | 'aegold' | 'seablue' | 'purple' | 'aegreen' | 'aered' | 'slate'
type Style = { variant: BadgeVariant; Icon: ComponentType<IconProps> }

const entityStyle: Record<EntityStatus, Style> = {
  PendingVerification: { variant: 'aegold', Icon: HourglassIcon },
  Active: { variant: 'aegreen', Icon: SuccessIcon },
  Suspended: { variant: 'purple', Icon: PauseIcon },
  Closed: { variant: 'slate', Icon: ProhibitIcon },
}

const itemStyle: Record<RegistryItemStatus, Style> = {
  Active: { variant: 'aegreen', Icon: SuccessIcon },
  Suspended: { variant: 'purple', Icon: PauseIcon },
  Expired: { variant: 'aegold', Icon: HourglassIcon },
  Revoked: { variant: 'aered', Icon: ErrorIcon },
  Cancelled: { variant: 'slate', Icon: ProhibitIcon },
}

/** Entity status: icon + text (never colour alone). Keyed so a change remounts the badge (see StatusBadge). */
export function EntityStatusBadge({ status }: { status: EntityStatus }) {
  const { t } = useLocale()
  const { variant, Icon } = entityStyle[status] ?? entityStyle.Closed
  return (
    <AegovBadge key={status} variant={variant}>
      <Icon className="size-3.5" />
      {t(`registryX.orgStatus.${status}`, { defaultValue: status })}
    </AegovBadge>
  )
}

export function ItemStatusBadge({ status }: { status: RegistryItemStatus }) {
  const { t } = useLocale()
  const { variant, Icon } = itemStyle[status] ?? itemStyle.Cancelled
  return (
    <AegovBadge key={status} variant={variant}>
      <Icon className="size-3.5" />
      {t(`registryX.itemStatus.${status}`, { defaultValue: status })}
    </AegovBadge>
  )
}
