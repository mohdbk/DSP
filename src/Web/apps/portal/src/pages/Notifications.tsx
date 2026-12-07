import { AegovButton, AegovLink } from '@aegov/designsystem-react'
import { ProblemAlert, notificationsApi, useLocale, useServerList, type NotificationItem, localePath } from '@dsp/shared'
import { BellIcon, CheckIcon, EmptyState, PageContainer, Loadable, PageHeader, Panel, cn, useEnterOnce } from '@dsp/ui'
import { useMemo, useState } from 'react'
import { onListArrowKeys } from '../components/NotificationsBell'
import { NotificationIcon, NotificationText } from '../components/NotificationRow'
import { ListPagination, SegmentedFilter } from '../components/ListControls'
import { LoadProblem } from '../components/LoadProblem'
import { placeholderNotifications } from '../lib/accountPlaceholders'
import { dayGroup, listNotifications, unreadOf, type DayGroup, type NotificationList } from '../lib/notifications'

const PAGE_SIZE = 20


export default function Notifications() {
  const { t } = useLocale()
  const list = useServerList<NotificationItem>((q, signal) => listNotifications(q, signal), { defaults: { sort: ['-createdAt'], pageSize: PAGE_SIZE, facets: ['read'] } })
  const { error, loading, reload } = list
  const data = list.data as NotificationList | undefined
  const filter = list.query.filters.read?.[0] === 'false' ? 'unread' : 'all'
  const unreadCount = unreadOf(data)
  const [actionError, setActionError] = useState<unknown>()
  const markAll = async () => {
    try {
      await notificationsApi.markAllRead()
      reload()
    } catch (err) {
      setActionError(err)
    }
  }
  const markRead = (n: NotificationItem) => {
    if (!n.readAt) void notificationsApi.markRead(n.id).then(reload, setActionError)
  }
  // First load: the same page (lead, filter, day groups, rows) from sample placeholders, drawn as auto skeletons.
  // Personal data is never remembered, so the placeholders are generated (lib/accountPlaceholders).
  const pendingFirst = loading && !data
  // Cards enter with the first results only; later searches, filters and pages show at once.
  const enterOnce = useEnterOnce(!pendingFirst)
  const placeholders = useMemo(() => placeholderNotifications(5), [])
  const items = pendingFirst ? placeholders : (data?.items ?? [])
  const groups: Array<{ id: DayGroup; title: string }> = [
    { id: 'today', title: t('notifications.today') },
    { id: 'week', title: t('notifications.thisWeek') },
    { id: 'earlier', title: t('notifications.earlier') },
  ]

  return (
    <PageContainer as="main" id="main-content" className="pt-8 pb-16">
      <PageHeader
        title={t('notifications.title')}
        lead={
          data ? (
            t('notifications.unread', { count: unreadCount })
          ) : pendingFirst ? (
            <Loadable loading>
              <p>{t('notifications.unread', { count: 2 })}</p>
            </Loadable>
          ) : undefined
        }
        actions={
          data && unreadCount > 0 ? (
            <AegovButton className="gold-text" appearance="outline" onAegovButtonClick={() => void markAll()}>
              <CheckIcon aria-hidden="true" className="size-5" />
              {t('notifications.markAllRead')}
            </AegovButton>
          ) : undefined
        }
      />
      {(pendingFirst || (data && data.items.length > 0)) && (
        <Loadable loading={pendingFirst}>
        <div className="mb-6">
          <SegmentedFilter list={list} field="read" label={t('notifications.filter')} allLabel={t('notifications.filterAll')} options={[{ value: 'false', label: t('notifications.filterUnread') }]} />
        </div>
        </Loadable>
      )}
      {pendingFirst && (
        <p role="status" className="sr-only">
          {t('common.loading')}
        </p>
      )}
      <LoadProblem error={error} reload={reload} notFoundTitle={t('notifications.title')} backHref="/" backLabel={t('common.goHome')} />
      <ProblemAlert error={actionError} />
      {data && items.length === 0 && (
        <EmptyState icon={<BellIcon weight="duotone" className="size-9" />} title={filter === 'unread' ? t('notifications.noUnread') : t('notifications.caughtUp')}>
          {t('notifications.caughtUpText')}
        </EmptyState>
      )}
      {items.length > 0 && (
        <Loadable loading={pendingFirst}>
        <div className={cn('stagger-children flex flex-col gap-6', enterOnce)} onKeyDown={onListArrowKeys}>
          {groups.map((g) => {
            const inGroup = items.filter((n) => dayGroup(n.createdAt) === g.id)
            if (!inGroup.length) return null
            return (
              <Panel key={g.id} id={`notif-${g.id}`} title={g.title}>
                <ul className="-my-2 flex flex-col divide-y divide-aeblack-100">
                  {inGroup.map((n) => (
                    <li key={n.id} data-row className="py-2">
                      <AegovLink
                        href={localePath(n.applicationId ? `/applications/${n.applicationId}` : '/notifications')}
                        isBold={false}
                        onAegovLinkClick={() => markRead(n)}
                        extraClass={cn('-mx-3 flex! items-start gap-4 rounded-lg px-3 py-3 text-aeblack-800! no-underline! transition-colors duration-200 hover:bg-whitely-200', !n.readAt && 'bg-primary-50')}
                      >
                        <NotificationIcon n={n} />
                        <NotificationText n={n} clampBody={false} />
                      </AegovLink>
                    </li>
                  ))}
                </ul>
              </Panel>
            )
          })}
        </div>
        </Loadable>
      )}
      <ListPagination list={list} />
    </PageContainer>
  )
}
