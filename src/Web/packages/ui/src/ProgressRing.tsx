import type { ReactNode } from 'react'
import { cn } from './utils'

/**
 * Circular progress (data graphic, not an icon): `value` of `max`, animated with a CSS transition on the stroke
 * offset (motion-safe; instant under reduced motion). The label is rendered by the caller; the ring is decorative.
 */
export function ProgressRing({ value, max, className, children }: { value: number; max: number; className?: string; children?: ReactNode }) {
  const r = 26
  const c = 2 * Math.PI * r
  const ratio = max > 0 ? Math.min(1, value / max) : 0
  return (
    <span className={cn('relative grid size-16 shrink-0 place-items-center', className)}>
      <svg viewBox="0 0 64 64" aria-hidden="true" focusable="false" className="absolute inset-0 size-full -rotate-90">
        <circle cx="32" cy="32" r={r} fill="none" strokeWidth="6" className="stroke-whitely-400" />
        <circle
          cx="32"
          cy="32"
          r={r}
          fill="none"
          strokeWidth="6"
          strokeLinecap="round"
          strokeDasharray={c}
          strokeDashoffset={c * (1 - ratio)}
          className={cn('transition-ring', ratio >= 1 ? 'stroke-aegreen-600' : 'stroke-primary-600')}
        />
      </svg>
      <span className="relative text-sm font-semibold tabular-nums text-aeblack-800">{children}</span>
    </span>
  )
}
