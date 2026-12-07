import { CheckCircleIcon, CircleIcon } from '@phosphor-icons/react'
import type { ReactNode } from 'react'
import { cn } from '@/lib/utils'

export interface TimelineEntry {
  key: string
  title: ReactNode
  /** Extra marker next to the title (a status badge…). */
  badge?: ReactNode
  /** Time and actor line. */
  meta?: ReactNode
  /** Note, links, details. */
  body?: ReactNode
  /** done = check, current = filled dot (the step in progress), event = small dot (an audit entry). */
  marker?: 'done' | 'current' | 'event'
}

/** The one vertical timeline: application status history, task audit trails and record history all use it. */
export function Timeline({ entries, className, label }: { entries: TimelineEntry[]; className?: string; label?: string }) {
  return (
    <ol className={cn('relative flex flex-col', className)} aria-label={label}>
      {entries.map((e, i) => {
        const last = i === entries.length - 1
        const marker = e.marker ?? 'event'
        return (
          <li key={e.key} className="relative flex gap-3 pb-5 last:pb-0">
            {!last && <span aria-hidden="true" className="absolute start-2 top-5 bottom-0 w-px bg-border" />}
            <span
              aria-hidden="true"
              className={cn(
                'relative z-10 mt-0.5 flex size-4 shrink-0 items-center justify-center rounded-full bg-card',
                marker === 'done' ? 'text-success' : marker === 'current' ? 'text-primary' : 'text-primary/70',
              )}
            >
              {marker === 'done' ? (
                <CheckCircleIcon weight="fill" className="size-4" />
              ) : marker === 'current' ? (
                <CircleIcon weight="fill" className="size-3" />
              ) : (
                <span className="size-2 rounded-full bg-current" />
              )}
            </span>
            <div className="min-w-0 flex-1 space-y-0.5">
              <div className="flex flex-wrap items-center gap-x-2 gap-y-1">
                <span className="text-sm font-medium">{e.title}</span>
                {e.badge}
              </div>
              {e.meta && <p className="text-xs text-muted-foreground">{e.meta}</p>}
              {e.body}
            </div>
          </li>
        )
      })}
    </ol>
  )
}
