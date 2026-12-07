import { SpinnerGapIcon } from '@phosphor-icons/react'
import { cn } from '@/lib/utils'

/** Loading indicator for buttons (keeps the label; the only infinite animation allowed). */
export function Spinner({ className }: { className?: string }) {
  return <SpinnerGapIcon aria-hidden="true" className={cn('size-4 animate-spin', className)} />
}
