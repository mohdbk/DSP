import { tasksApi, useLocale, type HumanTask } from '@/shared'
import { ArrowSquareOutIcon, HandGrabbingIcon, ArrowUUpLeftIcon, TrayIcon } from '@phosphor-icons/react'
import { useState } from 'react'
import { Link } from 'react-router'
import { toast } from 'sonner'
import { P } from '@/access/permissions'
import { useAccess } from '@/access/useAccess'
import { EmptyState, TableCard } from '@/components/app/Page'
import { problemText } from '@/components/app/problem'
import { Spinner } from '@/components/app/Spinner'
import { TaskStatusBadge } from '@/components/app/StatusBadges'
import { Button } from '@/components/ui/button'
import { Checkbox } from '@/components/ui/checkbox'
import { Table, TableBody, TableCaption, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { Tooltip, TooltipContent, TooltipTrigger } from '@/components/ui/tooltip'
import { cn } from '@/lib/utils'
import { TaskOutcomes } from './CompleteTaskDialog'
import { useQueueNames } from '../queues/queueNames'
import { DueBadge } from './DueBadge'

/**
 * Tasks data table with claim / release / complete according to permissions and assignment. With `selected` and
 * `onSelectedChange`, rows get checkboxes for bulk actions (active tasks only).
 */
export function TaskTable({
  tasks,
  onChanged,
  hideApplicationLink,
  selected,
  onSelectedChange,
  caption,
}: {
  tasks: HumanTask[]
  onChanged: () => void
  hideApplicationLink?: boolean
  selected?: ReadonlySet<string>
  onSelectedChange?: (next: Set<string>) => void
  /** Accessible table name (defaults to the inbox title). */
  caption?: string
}) {
  const { t, l, formatDate, formatDateTime } = useLocale()
  const { has, me } = useAccess()
  const canWork = has(P.tasksWork)
  const [busy, setBusy] = useState<string>()
  const [now] = useState(() => Date.now())
  const { label: queueLabel } = useQueueNames()

  const run = async (task: HumanTask, kind: 'claim' | 'release') => {
    setBusy(task.id)
    try {
      await (kind === 'claim' ? tasksApi.claim(task.id) : tasksApi.release(task.id))
      toast.success(t(kind === 'claim' ? 'toast.taskClaimed' : 'toast.taskReleased', { ref: task.referenceNumber }))
      onChanged()
    } catch (err) {
      toast.error(problemText(err, t('common.errorTitle')))
    } finally {
      setBusy(undefined)
    }
  }

  if (tasks.length === 0) return <EmptyState icon={TrayIcon} title={t('tasks.empty')} description={t('tasks.emptyHint')} />

  const selectable = !!selected && !!onSelectedChange
  const activeIds = tasks.filter((x) => x.status === 'Open' || x.status === 'Claimed').map((x) => x.id)
  const allSelected = selectable && activeIds.length > 0 && activeIds.every((id) => selected.has(id))
  const toggle = (id: string, on: boolean) => {
    const next = new Set(selected)
    if (on) next.add(id)
    else next.delete(id)
    onSelectedChange?.(next)
  }

  return (
    <TableCard>
      <Table>
        <TableCaption className="sr-only">{caption ?? t('tasks.title')}</TableCaption>
        <TableHeader>
          <TableRow className="hover:bg-transparent">
            {selectable && (
              <TableHead className="w-8">
                <Checkbox
                  aria-label={t('tasksBulk.selectAll')}
                  checked={allSelected}
                  disabled={activeIds.length === 0}
                  onCheckedChange={(v) => onSelectedChange?.(v === true ? new Set(activeIds) : new Set())}
                />
              </TableHead>
            )}
            <TableHead>{t('tasks.task')}</TableHead>
            {!hideApplicationLink && <TableHead>{t('tasks.reference')}</TableHead>}
            <TableHead className="hidden xl:table-cell">{t('tasks.queue')}</TableHead>
            <TableHead>{t('tasks.assignee')}</TableHead>
            <TableHead className="hidden 2xl:table-cell">{t('tasks.created')}</TableHead>
            <TableHead>{t('tasks.due')}</TableHead>
            <TableHead>{t('tasks.status')}</TableHead>
            <TableHead className="text-end">{t('tasks.actions')}</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {tasks.map((task) => {
            const mine = task.status === 'Claimed' && task.assigneeId === me.userId
            return (
              <TableRow key={task.id} data-state={selected?.has(task.id) ? 'selected' : undefined}>
                {selectable && (
                  <TableCell className="w-8">
                    <Checkbox
                      aria-label={t('tasksBulk.select', { ref: task.referenceNumber || l(task.title) })}
                      checked={selected.has(task.id)}
                      disabled={!(task.status === 'Open' || task.status === 'Claimed')}
                      onCheckedChange={(v) => toggle(task.id, v === true)}
                    />
                  </TableCell>
                )}
                <TableCell className="min-w-48 max-w-72 whitespace-normal">
                  <span className="block font-medium">{l(task.title)}</span>
                  {l(task.serviceName) && <span className="block text-xs text-muted-foreground">{l(task.serviceName)}</span>}
                </TableCell>
                {!hideApplicationLink && (
                  <TableCell>
                    <Link
                      to={`/applications/${task.applicationId}`}
                      className={cn('text-xs font-medium text-primary underline-offset-4 hover:underline', task.referenceNumber && 'font-mono')}
                      dir={task.referenceNumber ? 'ltr' : undefined}
                    >
                      {task.referenceNumber || t('tasks.open')}
                    </Link>
                  </TableCell>
                )}
                <TableCell className="hidden text-muted-foreground xl:table-cell">{queueLabel(task.queue)}</TableCell>
                <TableCell>{task.assigneeName ? <span dir="auto">{l(task.assigneeName)}</span> : <span className="text-muted-foreground">{t('tasks.unassigned')}</span>}</TableCell>
                <TableCell className="hidden text-muted-foreground 2xl:table-cell" title={formatDateTime(task.createdAt)}>
                  {formatDate(task.createdAt)}
                </TableCell>
                <TableCell>
                  <DueBadge task={task} now={now} />
                </TableCell>
                <TableCell>
                  <TaskStatusBadge status={task.status} />
                </TableCell>
                <TableCell>
                  <div className="flex items-center justify-end gap-1.5">
                    {canWork && task.status === 'Open' && (
                      <Button size="sm" variant="outline" disabled={busy === task.id} onClick={() => void run(task, 'claim')}>
                        {busy === task.id ? <Spinner /> : <HandGrabbingIcon aria-hidden="true" />}
                        {t('tasks.claim')}
                      </Button>
                    )}
                    {canWork && mine && (
                      <>
                        <TaskOutcomes task={task} onCompleted={onChanged} compact />
                        <Tooltip>
                          <TooltipTrigger asChild>
                            <Button size="icon-sm" variant="ghost" disabled={busy === task.id} aria-label={`${t('tasks.release')}: ${task.referenceNumber}`} onClick={() => void run(task, 'release')}>
                              {busy === task.id ? <Spinner /> : <ArrowUUpLeftIcon className="rtl:-scale-x-100" aria-hidden="true" />}
                            </Button>
                          </TooltipTrigger>
                          <TooltipContent>{t('tasks.release')}</TooltipContent>
                        </Tooltip>
                      </>
                    )}
                    {!hideApplicationLink && (
                      <Tooltip>
                        <TooltipTrigger asChild>
                          <Button size="icon-sm" variant="ghost" asChild>
                            <Link to={`/applications/${task.applicationId}`} aria-label={`${t('tasks.open')}: ${task.referenceNumber}`}>
                              <ArrowSquareOutIcon className="rtl:-scale-x-100" aria-hidden="true" />
                            </Link>
                          </Button>
                        </TooltipTrigger>
                        <TooltipContent>{t('tasks.open')}</TooltipContent>
                      </Tooltip>
                    )}
                  </div>
                </TableCell>
              </TableRow>
            )
          })}
        </TableBody>
      </Table>
    </TableCard>
  )
}
