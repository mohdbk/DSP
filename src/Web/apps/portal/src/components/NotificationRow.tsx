import { useLocale, type NotificationItem } from '@dsp/shared'
import { IconTile, cn } from '@dsp/ui'
import { lookFor, relativeTime, useNotificationTypes } from '../lib/notifications'

/** The shared icon tile, toned by kind (the title text always states the status too); filled while unread. */
export function NotificationIcon({ n, size = 'md' }: { n: NotificationItem; size?: 'sm' | 'md' }) {
  const { Icon, tone } = lookFor(n, useNotificationTypes())
  return <IconTile icon={Icon} tone={tone} size={size} weight={n.readAt ? 'regular' : 'fill'} />
}

/** Title (bold when unread) + one-line body + relative time (absolute date as tooltip) + unread dot. */
export function NotificationText({ n, clampBody = true }: { n: NotificationItem; clampBody?: boolean }) {
  const { t, l, locale, formatDateTime } = useLocale()
  const type = lookFor(n, useNotificationTypes()).type
  const typeName = type ? l(type.name) : ''
  return (
    <span className="flex min-w-0 flex-1 flex-col gap-0.5 text-start">
      <span className="flex items-start gap-2">
        <span className={cn('min-w-0 flex-1 text-aeblack-800', n.readAt ? 'font-medium' : 'font-semibold')}>{l(n.title)}</span>
        {!n.readAt && (
          <span className="mt-1.5 size-2.5 shrink-0 rounded-full bg-primary-600">
            <span className="sr-only">{t('notifications.unreadDot')}</span>
          </span>
        )}
      </span>
      <span className={cn('text-sm text-aeblack-600', clampBody && 'truncate')}>{l(n.body)}</span>
      <span className="flex flex-wrap items-center gap-x-2 text-xs text-aeblack-500">
        <time dateTime={n.createdAt} title={formatDateTime(n.createdAt)}>
          {relativeTime(n.createdAt, locale)}
        </time>
        {typeName && (
          <>
            <span aria-hidden="true">·</span>
            <span>{typeName}</span>
          </>
        )}
      </span>
    </span>
  )
}
