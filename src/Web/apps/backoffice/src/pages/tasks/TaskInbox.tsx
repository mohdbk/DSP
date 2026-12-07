import { taskInboxApi, tasksApi, useAsync, useLocale, useServerList, type HumanTask, type ListQuery, type TaskScope } from '@/shared'
import { ArrowSquareOutIcon, ArrowUUpLeftIcon, HandGrabbingIcon, LightningIcon, TrayIcon } from '@phosphor-icons/react'
import { useCallback, useState } from 'react'
import { useLocation, useNavigate, useSearchParams } from 'react-router'
import { toast } from 'sonner'
import { P } from '@/access/permissions'
import { useAccess } from '@/access/useAccess'
import { DataTable, NameCell, type DataColumn, type FilterDef, type RowAction } from '@/components/app/DataTable'
import { Page, PageHeader } from '@/components/app/Page'
import { problemText } from '@/components/app/problem'
import { Spinner } from '@/components/app/Spinner'
import { TaskStatusBadge } from '@/components/app/StatusBadges'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Tabs, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { useQueueNames } from '../queues/queueNames'
import { BulkTaskBar } from './BulkTaskBar'
import { DueBadge } from './DueBadge'

const SCOPES: TaskScope[] = ['mine', 'available', 'all']

/** Link to an application that remembers the inbox (tab and filters), so the breadcrumb and "Back to inbox" return here. */
export function inboxLink(applicationId: string, inboxSearch: string) {
  return `/applications/${applicationId}?from=tasks&back=${encodeURIComponent(inboxSearch)}`
}

/** "Claim next task": claims the next available task in the officer's queues and opens it. */
export function useClaimNext() {
  const { t } = useLocale()
  const navigate = useNavigate()
  const [busy, setBusy] = useState(false)
  const claimNext = useCallback(
    async (inboxSearch = '?scope=mine') => {
      setBusy(true)
      try {
        const task = await taskInboxApi.next()
        if (!task) {
          toast.info(t('inbox.noneAvailable'))
          return false
        }
        toast.success(t('toast.taskClaimed', { ref: task.referenceNumber }))
        navigate(inboxLink(task.applicationId, inboxSearch))
        return true
      } catch (err) {
        toast.error(problemText(err, t('common.errorTitle')))
        return false
      } finally {
        setBusy(false)
      }
    },
    [navigate, t],
  )
  return { claimNext, busy }
}

export default function TaskInbox() {
  const { t, l, formatDate, formatDateTime, formatNumber } = useLocale()
  const { has, me } = useAccess()
  const navigate = useNavigate()
  const { search } = useLocation()
  const [params, setParams] = useSearchParams()
  const scope = (SCOPES as string[]).includes(params.get('scope') ?? '') ? (params.get('scope') as TaskScope) : 'mine'
  const canWork = has(P.tasksWork)
  const supervisor = has(P.tasksReassign)
  const bulk = supervisor && scope !== 'mine'
  const { queues, label: queueLabel } = useQueueNames()
  const counts = useAsync((signal) => taskInboxApi.counts(signal), `task-counts:${search}`)
  const { claimNext, busy: claiming } = useClaimNext()
  const [selected, setSelected] = useState<Set<string>>(() => new Set())
  const [busyRow, setBusyRow] = useState<string>()
  const [now] = useState(() => Date.now())

  const fetcher = useCallback((query: ListQuery, signal: AbortSignal) => taskInboxApi.list(scope, query, signal), [scope])
  const list = useServerList<HumanTask>(fetcher, {
    key: scope,
    defaults: { sort: ['dueAt'], facets: ['queue', 'serviceCode', 'status'] },
  })

  const reloadAll = () => {
    list.reload()
    counts.reload()
  }

  const act = async (task: HumanTask, kind: 'claim' | 'claimOpen' | 'release') => {
    setBusyRow(task.id)
    try {
      await (kind === 'release' ? tasksApi.release(task.id) : tasksApi.claim(task.id))
      toast.success(t(kind === 'release' ? 'toast.taskReleased' : 'toast.taskClaimed', { ref: task.referenceNumber }))
      if (kind === 'claimOpen') navigate(inboxLink(task.applicationId, search))
      else reloadAll()
    } catch (err) {
      toast.error(problemText(err, t('common.errorTitle')))
    } finally {
      setBusyRow(undefined)
    }
  }

  const filters: FilterDef[] = [
    { field: 'queue', label: t('tasks.queue'), kind: 'multiSelect', facet: true, formatValue: queueLabel, options: queues.length ? queues.map((q) => ({ value: q.queue, label: queueLabel(q.queue) })) : undefined },
    { field: 'serviceCode', label: t('inbox.service'), kind: 'multiSelect', facet: true },
    {
      field: 'sla',
      label: t('tasks.slaFilter'),
      kind: 'select',
      options: [
        { value: 'overdue', label: t('tasks.overdue') },
        { value: 'dueSoon', label: t('tasks.dueSoon') },
        { value: 'onTrack', label: t('tasks.onTrack') },
      ],
    },
    ...(scope === 'all'
      ? ([
          {
            field: 'assignee',
            label: t('tasks.assignee'),
            kind: 'select',
            options: [
              { value: 'me', label: t('inbox.assignedToMe') },
              { value: 'none', label: t('tasks.unassigned') },
            ],
          },
          {
            field: 'status',
            label: t('tasks.status'),
            kind: 'multiSelect',
            facet: true,
            options: (['Open', 'Claimed', 'Completed', 'Cancelled'] as const).map((s) => ({ value: s, label: t(`tasks.taskStatus.${s}`, { defaultValue: s }) })),
          },
        ] satisfies FilterDef[])
      : []),
  ]

  const columns: DataColumn<HumanTask>[] = [
    {
      id: 'title',
      header: t('tasks.task'),
      cell: (task) => <NameCell to={inboxLink(task.applicationId, search)} name={l(task.title)} secondary={l(task.serviceName)} />,
      className: 'min-w-48 whitespace-normal',
    },
    {
      id: 'referenceNumber',
      header: t('tasks.reference'),
      sortable: true,
      cell: (task) => (
        <span dir="ltr" className="font-mono text-xs">
          {task.referenceNumber || t('common.noValue')}
        </span>
      ),
    },
    { id: 'queue', header: t('tasks.queue'), hideBelow: 'xl', sortable: true, cell: (task) => <span className="text-muted-foreground">{queueLabel(task.queue)}</span> },
    {
      id: 'assignee',
      header: t('tasks.assignee'),
      sortable: 'assigneeName',
      cell: (task) =>
        task.assigneeName ? (
          <span dir="auto">{task.assigneeId === me.userId ? t('inbox.you') : l(task.assigneeName)}</span>
        ) : (
          <span className="text-muted-foreground">{t('tasks.unassigned')}</span>
        ),
    },
    {
      id: 'createdAt',
      header: t('tasks.created'),
      sortable: true,
      hideBelow: 'lg',
      cell: (task) => (
        <span className="text-muted-foreground tabular-nums" title={formatDateTime(task.createdAt)}>
          {formatDate(task.createdAt)}
        </span>
      ),
    },
    { id: 'dueAt', header: t('tasks.due'), sortable: true, cell: (task) => <DueBadge task={task} now={now} /> },
    { id: 'status', header: t('tasks.status'), hideBelow: 'md', cell: (task) => <TaskStatusBadge status={task.status} /> },
  ]

  const rowActions = (task: HumanTask): RowAction[] => {
    const mine = task.status === 'Claimed' && task.assigneeId === me.userId
    const busy = busyRow === task.id
    return [
      { label: t('tasks.open'), icon: ArrowSquareOutIcon, href: inboxLink(task.applicationId, search) },
      ...(canWork && task.status === 'Open'
        ? [
            { label: t('inbox.claimOpen'), icon: LightningIcon, onSelect: () => void act(task, 'claimOpen'), disabled: busy },
            { label: t('tasks.claim'), icon: HandGrabbingIcon, onSelect: () => void act(task, 'claim'), disabled: busy },
          ]
        : []),
      ...(canWork && mine ? [{ label: t('tasks.release'), icon: ArrowUUpLeftIcon, onSelect: () => void act(task, 'release'), disabled: busy, separatorBefore: true }] : []),
    ]
  }

  const countFor = (s: TaskScope) => (s === 'mine' ? counts.data?.mine : s === 'available' ? counts.data?.available : (counts.data?.all ?? undefined))
  const available = counts.data?.available ?? 0
  const tasks = list.data?.items ?? []

  return (
    <Page>
      <PageHeader
        title={t('tasks.title')}
        description={t('tasks.lead')}
        actions={
          canWork && (
            <Button onClick={() => void claimNext(search || '?scope=mine')} disabled={claiming || (counts.data !== undefined && available === 0)}>
              {claiming ? <Spinner /> : <LightningIcon aria-hidden="true" />}
              {t('inbox.claimNext')}
            </Button>
          )
        }
      />
      <DataTable
        id="tasks"
        list={list}
        caption={t('tasks.title')}
        searchLabel={t('inbox.search')}
        columns={columns}
        rowKey={(task) => task.id}
        filters={filters}
        rowActions={rowActions}
        selection={bulk ? { selected, onChange: setSelected, isSelectable: (id) => ['Open', 'Claimed'].includes(tasks.find((x) => x.id === id)?.status ?? '') } : undefined}
        selectionBar={bulk && selected.size > 0 ? <BulkTaskBar tasks={tasks} selected={selected} onClear={() => setSelected(new Set())} onDone={reloadAll} /> : undefined}
        toolbarStart={
          <Tabs
            value={scope}
            onValueChange={(v) => {
              setSelected(new Set())
              const next = new URLSearchParams(params)
              next.set('scope', v)
              next.delete('page')
              setParams(next, { replace: true })
            }}
          >
            <TabsList>
              {SCOPES.filter((s) => s !== 'all' || supervisor || has(P.tasksView)).map((s) => {
                const n = countFor(s)
                return (
                  <TabsTrigger key={s} value={s}>
                    {t(`tasks.${s}`)}
                    {n !== undefined && (
                      <Badge variant="secondary" className="ms-0.5 h-5 min-w-5 rounded-full px-1.5 tabular-nums">
                        {formatNumber(n)}
                      </Badge>
                    )}
                  </TabsTrigger>
                )
              })}
            </TabsList>
          </Tabs>
        }
        empty={
          scope === 'mine' && available > 0 && canWork
            ? {
                icon: TrayIcon,
                title: t('inbox.mineEmptyTitle'),
                description: t('inbox.mineEmptyBody', { count: available, n: formatNumber(available) }),
                action: (
                  <Button onClick={() => void claimNext(search || '?scope=mine')} disabled={claiming}>
                    {claiming ? <Spinner /> : <LightningIcon aria-hidden="true" />}
                    {t('inbox.claimNext')}
                  </Button>
                ),
              }
            : { icon: TrayIcon, title: t('tasks.empty'), description: t('tasks.emptyHint') }
        }
      />
    </Page>
  )
}
