import { AegovBadge, AegovButton, AegovLink, AegovPopover } from '@aegov/designsystem-react'
import { listQuery, notificationsApi, useAsync, useLocale, type NotificationItem, localePath } from '@dsp/shared'
import { BellIcon, Skeleton, cn } from '@dsp/ui'
import { useEffect, useRef, useState, type KeyboardEvent } from 'react'
import { dayGroup, listNotifications, unreadOf } from '../lib/notifications'
import { NotificationIcon, NotificationText } from './NotificationRow'

const REFRESH_MS = 60_000

/** Arrow keys move between the focusable rows of a list (Home/End jump); Tab still works as usual. */
export function onListArrowKeys(e: KeyboardEvent<HTMLElement>) {
  if (!['ArrowDown', 'ArrowUp', 'Home', 'End'].includes(e.key)) return
  const items = [...e.currentTarget.querySelectorAll<HTMLElement>('[data-row] a')]
  if (!items.length) return
  const i = items.findIndex((el) => el === document.activeElement || el.contains(document.activeElement))
  const next = e.key === 'Home' ? 0 : e.key === 'End' ? items.length - 1 : e.key === 'ArrowDown' ? (i + 1) % items.length : (i - 1 + items.length) % items.length
  e.preventDefault()
  items[next].focus()
}

/**
 * Header bell (AEGOV popover): unread badge, latest 8 notifications grouped Today / Earlier with type icons,
 * relative times and unread dots; mark read on open; mark all; loading, error and empty states.
 * Refreshes every minute and when the window regains focus.
 */
export function NotificationsBell({ className }: { className?: string }) {
  const { t } = useLocale()
  const popover = useRef<HTMLAegovPopoverElement>(null)
  const { data, error, loading, reload } = useAsync((signal) => listNotifications(listQuery({ sort: ['-createdAt'], pageSize: 8, facets: ['read'] }), signal), 'notifications-bell')
  const unread = unreadOf(data)
  const [nudge, setNudge] = useState(0)
  // Unread count after the first load; null until then, so the initial fetch never counts as "new".
  const lastUnread = useRef<number | null>(null)

  useEffect(() => {
    const id = window.setInterval(reload, REFRESH_MS)
    const onFocus = () => reload()
    window.addEventListener('focus', onFocus)
    return () => {
      window.clearInterval(id)
      window.removeEventListener('focus', onFocus)
    }
  }, [reload])

  // One subtle nudge when new unread items arrive (motion-safe only).
  useEffect(() => {
    if (!data) return
    if (lastUnread.current !== null && unread > lastUnread.current) setNudge((n) => n + 1)
    lastUnread.current = unread
  }, [data, unread])

  const label = unread ? `${t('nav.notifications')} (${t('notifications.unread', { count: unread })})` : t('nav.notifications')
  const items = data?.items ?? []
  const today = items.filter((n) => dayGroup(n.createdAt) === 'today')
  const earlier = items.filter((n) => dayGroup(n.createdAt) !== 'today')

  const open = (n: NotificationItem) => {
    if (!n.readAt) void notificationsApi.markRead(n.id).then(reload)
    void popover.current?.closePopover()
  }

  const group = (title: string, list: NotificationItem[]) =>
    list.length > 0 && (
      <li>
        <p className="px-2 pt-2 pb-1 text-xs font-semibold tracking-wide text-aeblack-500 uppercase rtl:normal-case">{title}</p>
        <ul className="flex flex-col">
          {list.map((n) => (
            <li key={n.id} data-row>
              <AegovLink
                href={localePath(n.applicationId ? `/applications/${n.applicationId}` : '/notifications')}
                isBold={false}
                onAegovLinkClick={() => open(n)}
                extraClass={cn('flex! items-start gap-3 rounded-lg px-2 py-2.5 text-aeblack-800! no-underline! hover:bg-aeblack-50', !n.readAt && 'bg-primary-50/40')}
              >
                <NotificationIcon n={n} size="sm" />
                <NotificationText n={n} />
              </AegovLink>
            </li>
          ))}
        </ul>
      </li>
    )

  return (
    <AegovPopover ref={popover} position="bottom" align="end" onAegovPopoverOpen={reload}>
      {/* The popover's trigger is the first child: a positioned wrapper so the count badge can sit on the button's corner. */}
      <span className={cn('relative inline-flex', className)}>
        <AegovButton className="group" appearance="link" variant="neutral-max" size="sm" isIcon aria-label={label}>
          <BellIcon key={nudge} aria-hidden="true" className={cn('size-5 origin-top transition-transform duration-200 ease-out motion-safe:group-hover:-rotate-12', nudge > 0 && 'motion-safe:animate-nudge')} weight={unread > 0 ? 'fill' : 'regular'} />
        </AegovButton>
        {unread > 0 && (
          // Pops only when new notifications arrive while the page is open (same signal as the bell's nudge), never on load.
          <AegovBadge key={nudge} variant="aered" appearance="solid" size="xs" aria-hidden="true" className={cn('pointer-events-none absolute -top-1.5 -end-1.5', nudge > 0 && 'motion-safe:animate-pop')}>
            {unread > 99 ? '99+' : unread}
          </AegovBadge>
        )}
      </span>
      <div slot="popover-content" className="flex w-pop-sm flex-col motion-safe:animate-drop-in">
        <div className="flex items-center justify-between gap-2 border-b border-aeblack-100 pb-2.5">
          <p className="flex items-center gap-2 text-lg font-semibold text-aeblack-800">
            {t('notifications.title')}
            {unread > 0 && (
              <span className="rounded-full bg-primary-50 px-2 py-0.5 text-xs font-semibold text-primary-800">
                {unread > 99 ? '99+' : unread}
                <span className="sr-only"> {t('notifications.unread', { count: unread })}</span>
              </span>
            )}
          </p>
          {unread > 0 && (
            <AegovButton appearance="link" size="sm" className="gold-text" onAegovButtonClick={() => void notificationsApi.markAllRead().then(reload)}>
              {t('notifications.markAllRead')}
            </AegovButton>
          )}
        </div>
        <div className="max-h-pop-list overflow-y-auto overscroll-contain py-1">
          {loading && !data && (
            <div className="flex flex-col gap-3 py-3" aria-hidden="true">
              {[0, 1, 2].map((i) => (
                <div key={i} className="flex gap-3 px-2">
                  <Skeleton className="size-9 rounded-lg" />
                  <div className="flex flex-1 flex-col gap-1.5">
                    <Skeleton className="h-4 w-3/4" />
                    <Skeleton className="h-3 w-full" />
                  </div>
                </div>
              ))}
            </div>
          )}
          {!!error && !data && (
            <div className="flex flex-col items-center gap-2 py-6 text-center text-sm text-aeblack-600">
              <p>{t('notifications.loadError')}</p>
              <AegovButton appearance="outline" size="sm" className="gold-text" onAegovButtonClick={reload}>
                {t('common.retry')}
              </AegovButton>
            </div>
          )}
          {data && items.length === 0 && (
            <div className="flex flex-col items-center gap-2 px-4 py-8 text-center">
              <span aria-hidden="true" className="grid size-12 place-items-center rounded-lg bg-primary-50 text-primary-700">
                <BellIcon weight="duotone" className="size-7" />
              </span>
              <p className="font-semibold text-aeblack-800">{t('notifications.caughtUp')}</p>
              <p className="text-sm text-aeblack-600">{t('notifications.caughtUpText')}</p>
            </div>
          )}
          {items.length > 0 && (
            <ul className="flex flex-col" onKeyDown={onListArrowKeys}>
              {group(t('notifications.today'), today)}
              {group(t('notifications.earlier'), earlier)}
            </ul>
          )}
        </div>
        <div className="border-t border-aeblack-100 pt-2.5">
          <AegovLink href={localePath('/notifications')} onAegovLinkClick={() => void popover.current?.closePopover()}>
            {t('notifications.viewAll')}
          </AegovLink>
        </div>
      </div>
    </AegovPopover>
  )
}
