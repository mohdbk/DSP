import { useLocale } from '@/shared'
import { BuildingsIcon, CheckCircleIcon, ClockIcon, HourglassLowIcon, PauseCircleIcon, ProhibitIcon, UserIcon, XCircleIcon, type Icon } from '@phosphor-icons/react'
import { Link } from 'react-router'
import { ToneBadge, type Tone } from '@/components/app/StatusBadges'
import type { EntityStatus, ItemHolder, RegistryItemStatus } from './api'

const entityTone: Record<EntityStatus, [Tone, Icon]> = {
  PendingVerification: ['gold', HourglassLowIcon],
  Active: ['green', CheckCircleIcon],
  Suspended: ['purple', PauseCircleIcon],
  Closed: ['slate', ProhibitIcon],
}

const itemTone: Record<RegistryItemStatus, [Tone, Icon]> = {
  Active: ['green', CheckCircleIcon],
  Suspended: ['purple', PauseCircleIcon],
  Expired: ['gold', ClockIcon],
  Revoked: ['red', XCircleIcon],
  Cancelled: ['slate', ProhibitIcon],
}

export function EntityStatusBadge({ status }: { status: EntityStatus }) {
  const { t } = useLocale()
  const [tone, icon] = entityTone[status] ?? ['slate', ClockIcon]
  return <ToneBadge tone={tone} icon={icon} label={t(`registry.orgStatus.${status}`, { defaultValue: status })} />
}

export function ItemStatusBadge({ status }: { status: RegistryItemStatus }) {
  const { t } = useLocale()
  const [tone, icon] = itemTone[status] ?? ['slate', ClockIcon]
  return <ToneBadge tone={tone} icon={icon} label={t(`registry.itemStatus.${status}`, { defaultValue: status })} />
}

/** The holder's name with its kind; entities link to their registry page. */
export function HolderCell({ holder }: { holder: ItemHolder }) {
  const { t, l } = useLocale()
  const HolderIcon = holder.kind === 'Entity' ? BuildingsIcon : UserIcon
  const name = l(holder.name) || holder.id
  return (
    <span className="inline-flex min-w-0 items-center gap-1.5">
      <HolderIcon className="size-4 shrink-0 text-muted-foreground" aria-hidden="true" />
      <span className="sr-only">{t(`entities.holderKind.${holder.kind}`)}: </span>
      {holder.kind === 'Entity' ? (
        <Link to={`/registry/entities/${holder.id}`} className="truncate text-primary underline-offset-4 hover:underline">
          {name}
        </Link>
      ) : (
        <span className="truncate">{name}</span>
      )}
    </span>
  )
}
