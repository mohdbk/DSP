import { useLocale, type HumanTask, type TaskEvent } from '@/shared'
import { ClockCounterClockwiseIcon } from '@phosphor-icons/react'
import { useActorLabel } from '@/components/app/actors'
import { TaskStatusBadge } from '@/components/app/StatusBadges'
import { Timeline } from '@/components/app/Timeline'
import { useQueueNames } from '../queues/queueNames'

const KNOWN_ACTIONS = ['Created', 'Claimed', 'Released', 'Assigned', 'AssignmentSkipped', 'Escalated', 'Completed', 'TimedOut', 'Cancelled']

/** Audit trail of every task of an application (created, claimed, assigned and why, escalated, completed…). */
export function TaskHistory({ tasks, people }: { tasks: HumanTask[]; people?: Record<string, string | undefined> }) {
  const { t, l, formatDateTime } = useLocale()
  const actor = useActorLabel(people)
  const { label: queueLabel } = useQueueNames()
  const withHistory = [...tasks].filter((x) => (x.history?.length ?? 0) > 0).sort((a, b) => a.createdAt.localeCompare(b.createdAt))
  if (withHistory.length === 0) return null
  const meta = (e: TaskEvent) => (
    <>
      <time dateTime={e.at}>{formatDateTime(e.at)}</time>
      {e.by && (
        <>
          {' · '}
          {t('taskHistory.by')} <span dir="auto">{actor(e.by)}</span>
        </>
      )}
      {e.to && (
        <>
          {' · '}
          {t('taskHistory.to')} <span dir="auto">{queueLabel(e.to)}</span>
        </>
      )}
    </>
  )
  return (
    <section aria-labelledby="task-history" className="flex flex-col gap-3">
      <h2 id="task-history" className="flex items-center gap-2 text-base font-semibold">
        <ClockCounterClockwiseIcon aria-hidden="true" />
        {t('taskHistory.title')}
      </h2>
      <div className="flex flex-col gap-3">
        {withHistory.map((task) => (
          <div key={task.id} className="rounded-lg border bg-card p-4">
            <div className="mb-3 flex flex-wrap items-center gap-2">
              <span className="font-medium">{l(task.title)}</span>
              <TaskStatusBadge status={task.status} />
              <span className="text-xs text-muted-foreground">{queueLabel(task.queue)}</span>
            </div>
            <Timeline
              entries={(task.history ?? []).map((e, i) => ({
                key: `${e.at}-${i}`,
                title: KNOWN_ACTIONS.includes(e.action) ? t(`taskHistory.action.${e.action}`) : e.action,
                meta: meta(e),
                body: e.note ? <p className="text-xs text-muted-foreground">{e.note}</p> : undefined,
              }))}
            />
          </div>
        ))}
      </div>
    </section>
  )
}
