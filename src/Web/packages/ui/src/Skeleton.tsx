import { Check } from '@phosphor-icons/react'
import type { ReactNode } from 'react'
import { Fact, FactGrid, Panel } from './Cards'
import { useUiStrings } from './strings'
import { cn } from './utils'

/** Shimmer placeholder block (decorative). */
export function Skeleton({ className }: { className?: string }) {
  return <div aria-hidden="true" className={cn('skeleton', className)} />
}

/**
 * Auto skeleton: wrap the real component rendered with placeholder data. It keeps the component's exact geometry
 * (any change to the component changes its skeleton) and is painted as a shimmer placeholder (theme.css
 * `.moet-skeleton`). Inert and hidden from assistive technology: put `role="status"` + a label on the list around it.
 * Appears after 300 ms so fast loads never flash it.
 */
export function AutoSkeleton({ children, className }: { children: ReactNode; className?: string }) {
  return (
    <div aria-hidden="true" inert className={cn('moet-skeleton skeleton-delay h-full', className)}>
      {children}
    </div>
  )
}

/** The real content, or the same content as an auto skeleton while `loading` (one render path for both states). */
export function Loadable({ loading, children, className }: { loading: boolean; children: ReactNode; className?: string }) {
  return loading ? <AutoSkeleton className={className}>{children}</AutoSkeleton> : <>{children}</>
}

/** Grid of card placeholders while a list loads. */
export function SkeletonCards({ count = 6, className }: { count?: number; className?: string }) {
  const t = useUiStrings()
  return (
    <div role="status" aria-label={t('loading')} className={cn('skeleton-delay grid gap-4 grid-cols-cards', className)}>
      {Array.from({ length: count }, (_, i) => (
        <div key={i} className="flex min-h-58 flex-col gap-3 rounded-xl border border-aeblack-100 bg-whitely-50 p-6">
          <div className="mb-1 flex items-start justify-between gap-3">
            <Skeleton className="size-11 rounded-lg" />
            <Skeleton className="size-11 rounded-full" />
          </div>
          <Skeleton className="h-4 w-1/3" />
          <Skeleton className="h-6 w-3/4" />
          <Skeleton className="h-4 w-full" />
          <Skeleton className="h-4 w-5/6" />
          <div className="mt-auto border-t border-aeblack-100 pt-3.5">
            <Skeleton className="h-5 w-1/2" />
          </div>
        </div>
      ))}
    </div>
  )
}

/** Placeholder text of a typical length (painted as bars by the auto skeleton, never shown). */
const words = (n: number) => Array.from({ length: n }, () => 'placeholder').join(' ')

/**
 * Detail-page skeleton built from the real shared parts (header, `FactGrid` of `Fact`s, `Panel`s in the 2:1 grid),
 * painted by the auto skeleton, so it keeps the page's geometry and the content lands where the skeleton was.
 * `facts` is the number of key facts the page shows; `aside` adds the narrow right column.
 */
export function SkeletonDetail({ facts = 3, aside = true }: { facts?: number; aside?: boolean }) {
  // Six facts sit in two rows of three, like the service page; fewer share one row.
  const t = useUiStrings()
  return (
    <div role="status" aria-label={t('loading')}>
      <AutoSkeleton className="h-auto">
        <div className="mt-6 mb-6 max-w-3xl">
          <p>{words(4)}</p>
          <h1 className="mt-3 text-h4 leading-tight font-bold tracking-tight sm:text-h3">{words(3)}</h1>
        </div>
        {facts > 0 && (
          <FactGrid className={cn('mb-6', facts > 4 && 'lg:grid-cols-3')}>
            {Array.from({ length: facts }, (_, i) => (
              <Fact key={i} label={words(2)}>
                <span>{words(2)}</span>
              </Fact>
            ))}
          </FactGrid>
        )}
        <div className={cn('grid grid-cols-1 gap-6', aside && 'lg:grid-cols-3')}>
          <div className={cn('flex flex-col gap-6', aside && 'lg:col-span-2')}>
            <Panel title={words(2)}>
              <p>{words(18)}</p>
            </Panel>
            <Panel title={words(2)}>
              <p>{words(10)}</p>
            </Panel>
          </div>
          {aside && (
            <Panel title={words(2)}>
              <p>{words(12)}</p>
            </Panel>
          )}
        </div>
      </AutoSkeleton>
    </div>
  )
}

/** Table placeholder rows. */
export function SkeletonRows({ rows = 6 }: { rows?: number }) {
  const t = useUiStrings()
  return (
    <div role="status" aria-label={t('loading')} className="skeleton-delay flex flex-col gap-2 rounded-xl border border-aeblack-100 bg-whitely-50 p-4">
      {Array.from({ length: rows }, (_, i) => (
        <Skeleton key={i} className="h-10 w-full" />
      ))}
    </div>
  )
}

/** Animated success check (Phosphor check in a green disc: pop + check scale-in; static under reduced motion). */
export function SuccessCheck({ className }: { className?: string }) {
  return (
    <span aria-hidden="true" className={cn('relative grid size-20 place-items-center rounded-full bg-aegreen-50 text-aegreen-700 motion-safe:animate-pop', className)}>
      <span className="absolute inset-0 rounded-full ring-2 ring-aegreen-200 motion-safe:animate-ripple" />
      <Check weight="bold" className="size-10 motion-safe:animate-check-in" />
    </span>
  )
}
