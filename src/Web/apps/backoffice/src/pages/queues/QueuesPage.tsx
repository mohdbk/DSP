import { fetchList, queueAdminApi, useLocale, useServerList, type ListQuery, type QueueLeader, type QueueOverview } from '@/shared'
import { PencilSimpleIcon, PlusIcon, TrashIcon, UsersThreeIcon } from '@phosphor-icons/react'
import { useCallback, useState } from 'react'
import { Link } from 'react-router'
import { toast } from 'sonner'
import { P } from '@/access/permissions'
import { useAccess } from '@/access/useAccess'
import { DataTable, NameCell, type DataColumn, type FilterDef, type RowAction } from '@/components/app/DataTable'
import { Page, PageHeader } from '@/components/app/Page'
import { problemText } from '@/components/app/problem'
import { Spinner } from '@/components/app/Spinner'
import { StaffPicker } from '@/components/app/StaffPicker'
import { LField } from '@/components/fields'
import { useEmptyL } from '@/components/useEmptyL'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Separator } from '@/components/ui/separator'
import { invalidateQueueNames } from './queueNames'

/** A queue's display name (en/ar) and its team leaders (used by the "team leader of" rule; the least busy leader gets the task). */
function QueueDialog({ queue, onClose, onSaved }: { queue: QueueOverview; onClose: () => void; onSaved: () => void }) {
  const { t, l } = useLocale()
  const emptyL = useEmptyL()
  const [name, setName] = useState(queue.name ?? emptyL())
  const [leaders, setLeaders] = useState<QueueLeader[]>(queue.leaders)
  const [busy, setBusy] = useState(false)
  const update = (i: number, next: QueueLeader) => setLeaders((all) => all.map((x, j) => (j === i ? next : x)))

  const save = async () => {
    setBusy(true)
    try {
      const hasName = Object.values(name).some((v) => v?.trim())
      await queueAdminApi.save(queue.queue, { name: hasName ? name : null, leaders: leaders.filter((x) => x.userId.trim()).map((x) => ({ ...x, userId: x.userId.trim() })) })
      toast.success(t('queues.saved', { queue: (hasName && l(name)) || queue.queue }))
      invalidateQueueNames()
      onSaved()
      onClose()
    } catch (err) {
      toast.error(problemText(err, t('common.errorTitle')))
    } finally {
      setBusy(false)
    }
  }

  return (
    <Dialog open onOpenChange={(open) => !open && !busy && onClose()}>
      <DialogContent size="lg">
        <DialogHeader>
          <DialogTitle>{t('queues2.editTitle', { queue: (queue.name && l(queue.name)) || queue.queue })}</DialogTitle>
          <DialogDescription>
            {t('queues2.code')}: <span dir="ltr" className="font-mono">{queue.queue}</span>
          </DialogDescription>
        </DialogHeader>
        <LField id="queue-name" label={t('queues2.name')} hint={t('queues2.nameHint')} value={name} onChange={setName} />
        <Separator />
        <div className="flex flex-col gap-4">
          <div className="space-y-1">
            <h3 className="text-sm font-medium">{t('queues.leaders')}</h3>
            <p className="text-sm text-muted-foreground">{t('queues.editDescription')}</p>
          </div>
          {leaders.length === 0 && <p className="text-sm text-muted-foreground">{t('queues.noLeaders')}</p>}
          {leaders.map((leader, i) => (
            <div key={i} className="flex items-end gap-2">
              <StaffPicker
                id={`leader-${i}`}
                label={t('staff.leader', { n: i + 1 })}
                hint={i === 0 ? t('staff.pickerHint') : undefined}
                isRequired
                className="flex-1"
                value={leader.userId || null}
                fallbackLabel={l(leader.name) || undefined}
                onChange={(userId, member) => update(i, { userId: userId ?? '', name: member?.name ?? leader.name })}
              />
              <Button type="button" size="icon-sm" variant="ghost" className="mb-1" aria-label={t('queues.removeLeader')} onClick={() => setLeaders((all) => all.filter((_, j) => j !== i))}>
                <TrashIcon aria-hidden="true" />
              </Button>
            </div>
          ))}
          <Button type="button" variant="outline" size="sm" className="self-start" onClick={() => setLeaders((all) => [...all, { userId: '', name: emptyL() }])}>
            <PlusIcon aria-hidden="true" />
            {t('queues.addLeader')}
          </Button>
        </div>
        <DialogFooter>
          <Button variant="outline" onClick={onClose} disabled={busy}>
            {t('common.cancel')}
          </Button>
          <Button onClick={() => void save()} disabled={busy}>
            {busy && <Spinner />}
            {t('common.save')}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}

/** A count that opens the inbox filtered to it. */
function CountLink({ n, to, tone }: { n: number | undefined; to: string; tone?: 'danger' }) {
  const { formatNumber } = useLocale()
  if (n === undefined) return <span className="text-muted-foreground">–</span>
  if (n === 0) return <span className="text-muted-foreground tabular-nums">0</span>
  return (
    <Link to={to} className={tone === 'danger' ? 'font-medium text-destructive underline-offset-4 tabular-nums hover:underline' : 'font-medium underline-offset-4 tabular-nums hover:underline'}>
      {formatNumber(n)}
    </Link>
  )
}

/** Task queues: display names, workload, and team leaders. */
export default function QueuesPage() {
  const { t, l, formatDateTime } = useLocale()
  const { has } = useAccess()
  const canEdit = has(P.tasksReassign)
  const [editing, setEditing] = useState<QueueOverview>()
  const fetcher = useCallback((query: ListQuery, signal: AbortSignal) => fetchList<QueueOverview>('/workflow/queues', query, signal), [])
  const list = useServerList<QueueOverview>(fetcher, { defaults: { sort: ['-overdue', 'queue'] } })
  const inbox = (q: string, extra = '') => `/tasks?scope=all&f.queue=${encodeURIComponent(q)}${extra}`

  const filters: FilterDef[] = [
    { field: 'hasLeaders', label: t('queues2.hasLeaders'), kind: 'boolean' },
    { field: 'hasOverdue', label: t('queues2.hasOverdue'), kind: 'boolean' },
  ]
  const columns: DataColumn<QueueOverview>[] = [
    {
      id: 'queue',
      header: t('queues.queue'),
      sortable: true,
      cell: (q) => (
        <NameCell
          name={(q.name && l(q.name)) || q.queue}
          secondary={
            <span dir="ltr" className="font-mono">
              {q.queue}
            </span>
          }
        />
      ),
    },
    { id: 'open', header: t('queues2.open'), sortable: true, numeric: true, cell: (q) => <CountLink n={q.open} to={inbox(q.queue)} /> },
    { id: 'unassigned', header: t('queues2.unassigned'), sortable: true, numeric: true, cell: (q) => <CountLink n={q.unassigned} to={inbox(q.queue, '&f.assignee=none')} /> },
    { id: 'overdue', header: t('queues2.overdue'), sortable: true, numeric: true, cell: (q) => <CountLink n={q.overdue} to={inbox(q.queue, '&f.sla=overdue')} tone="danger" /> },
    {
      id: 'leaders',
      header: t('queues.leaders'),
      hideBelow: 'lg',
      className: 'whitespace-normal',
      cell: (q) =>
        q.leaders.length === 0 ? (
          <span className="text-muted-foreground">{t('queues.noLeadersShort')}</span>
        ) : (
          <span className="flex flex-wrap gap-x-3 gap-y-1">
            {q.leaders.map((x) => (
              <span key={x.userId}>{l(x.name) || x.userId}</span>
            ))}
          </span>
        ),
    },
    {
      id: 'updatedAt',
      header: t('queues.updated'),
      hideBelow: 'xl',
      cell: (q) => <span className="text-xs text-muted-foreground">{q.updatedAt ? `${formatDateTime(q.updatedAt)}${q.updatedBy ? ` · ${q.updatedBy}` : ''}` : t('common.noValue')}</span>,
    },
  ]
  const rowActions = (q: QueueOverview): RowAction[] => [
    { label: t('queues2.openTasks'), href: inbox(q.queue) },
    ...(canEdit ? [{ label: t('queues2.edit'), icon: PencilSimpleIcon, onSelect: () => setEditing(q), separatorBefore: true }] : []),
  ]

  return (
    <Page>
      <PageHeader title={t('queues.title')} description={t('queues2.lead')} />
      <DataTable
        id="queues"
        list={list}
        caption={t('queues.title')}
        columns={columns}
        rowKey={(q) => q.queue}
        filters={filters}
        rowActions={rowActions}
        empty={{ icon: UsersThreeIcon, title: t('queues.empty'), description: t('queues.emptyHint') }}
      />
      {editing && <QueueDialog queue={editing} onClose={() => setEditing(undefined)} onSaved={list.reload} />}
    </Page>
  )
}
