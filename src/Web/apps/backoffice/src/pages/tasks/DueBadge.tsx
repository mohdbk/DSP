import { useLocale, type HumanTask } from '@/shared'
import { ArrowBendUpRightIcon, ClockIcon, WarningIcon } from '@phosphor-icons/react'
import { useMemo } from 'react'
import { Badge } from '@/components/ui/badge'
import { Tooltip, TooltipContent, TooltipTrigger } from '@/components/ui/tooltip'
import { useQueueNames } from '../queues/queueNames'

const MINUTE = 60 * 1000
const HOUR = 60 * MINUTE
const DAY = 24 * HOUR

/** "in 3 hours", "2 days ago" (Latin digits in every language). */
export function useRelativeTime() {
  const { locale } = useLocale()
  const rtf = useMemo(() => new Intl.RelativeTimeFormat(`${locale}-u-nu-latn`, { numeric: 'auto', style: 'short' }), [locale])
  return (iso: string, now: number) => {
    const diff = new Date(iso).getTime() - now
    const abs = Math.abs(diff)
    if (abs < HOUR) return rtf.format(Math.round(diff / MINUTE), 'minute')
    if (abs < DAY) return rtf.format(Math.round(diff / HOUR), 'hour')
    return rtf.format(Math.round(diff / DAY), 'day')
  }
}

type SlaState = 'Overdue' | 'DueSoon' | 'OnTrack'

export function slaStateOf(task: HumanTask, now: number): SlaState | undefined {
  if (!task.dueAt || task.status === 'Completed' || task.status === 'Cancelled') return undefined
  const due = new Date(task.dueAt).getTime()
  return task.slaState && task.slaState !== 'None' ? (task.slaState as SlaState) : due < now ? 'Overdue' : due - now < DAY ? 'DueSoon' : 'OnTrack'
}

/**
 * SLA on one line: icon + state + relative due time (never colour alone; the exact time is in the tooltip). Uses the
 * server's SLA state (warning time and working calendar). An escalated task adds an icon whose tooltip names the queue
 * it came from.
 */
export function DueBadge({ task, now }: { task: HumanTask; now: number }) {
  const { t, formatDate, formatDateTime } = useLocale()
  const relative = useRelativeTime()
  const { label: queueLabel } = useQueueNames()
  if (!task.dueAt) return <span className="text-muted-foreground">{t('common.noValue')}</span>
  const when = formatDateTime(task.dueAt)
  const state = slaStateOf(task, now)
  if (!state)
    return (
      <span className="text-sm text-muted-foreground" title={when}>
        {formatDate(task.dueAt)}
      </span>
    )

  const { variant, Icon, label } =
    state === 'Overdue'
      ? { variant: 'red' as const, Icon: WarningIcon, label: t('tasks.overdue') }
      : state === 'DueSoon'
        ? { variant: 'camel' as const, Icon: ClockIcon, label: t('tasks.dueSoon') }
        : { variant: 'green' as const, Icon: ClockIcon, label: t('tasks.onTrack') }

  return (
    <span className="flex items-center gap-1.5 whitespace-nowrap">
      <Tooltip>
        <TooltipTrigger asChild>
          <Badge variant={variant} tabIndex={0}>
            <Icon aria-hidden="true" />
            {label}
          </Badge>
        </TooltipTrigger>
        <TooltipContent>{when}</TooltipContent>
      </Tooltip>
      <span className="text-xs text-muted-foreground tabular-nums">{relative(task.dueAt, now)}</span>
      {task.escalatedAt && (
        <Tooltip>
          <TooltipTrigger asChild>
            <span
              tabIndex={0}
              className="inline-flex size-5 items-center justify-center rounded-full border text-muted-foreground"
              aria-label={task.escalatedFrom ? t('tasks.escalatedFrom', { queue: queueLabel(task.escalatedFrom) }) : t('tasks.escalated')}
            >
              <ArrowBendUpRightIcon className="size-3 rtl:-scale-x-100" aria-hidden="true" />
            </span>
          </TooltipTrigger>
          <TooltipContent>
            {task.escalatedFrom ? t('tasks.escalatedFrom', { queue: queueLabel(task.escalatedFrom) }) : t('tasks.escalated')} · {formatDateTime(task.escalatedAt)}
          </TooltipContent>
        </Tooltip>
      )}
    </span>
  )
}
