import { AegovProgress } from '@aegov/designsystem-react'
import type { ReactNode, Ref } from 'react'
import { useUiStrings } from './strings'
import { cn } from './utils'

/**
 * Page content column aligned with the AEGOV header: `aegov-container` is the same rule the header's brand
 * and navigation rows use (max-width 1536 px, inline padding 12/20/14/24 px by breakpoint), so section content
 * starts and ends exactly where the navbar content does. Full-bleed backgrounds go on an outer element.
 */
export function PageContainer({ children, className, as: Tag = 'div', id, ref, ...aria }: { children?: ReactNode; className?: string; as?: 'div' | 'section' | 'main' | 'header' | 'nav'; id?: string; ref?: Ref<HTMLElement>; 'aria-labelledby'?: string; 'aria-label'?: string }) {
  return (
    <Tag ref={ref as never} id={id} className={cn('aegov-container', className)} {...aria}>
      {children}
    </Tag>
  )
}

/**
 * Page title block: one h1 per page, lead and actions; a hairline separates it from the page content (same rhythm
 * on every inner page). `eyebrow` is accepted for compatibility but never rendered (DESIGN.md: no eyebrows).
 */
export function PageHeader({ title, lead, actions, children, className }: { title: ReactNode; eyebrow?: ReactNode; lead?: ReactNode; actions?: ReactNode; children?: ReactNode; className?: string }) {
  return (
    <div className={cn('mb-8 flex flex-wrap items-end justify-between gap-4 border-b border-aeblack-100 pb-8', className)}>
      <div className="max-w-3xl">
        {children}
        <h1 className="text-h4 font-bold tracking-tight text-balance text-aeblack-800 sm:text-h3">{title}</h1>
        {lead && <div className="mt-3 text-lg text-pretty text-aeblack-600">{lead}</div>}
      </div>
      {actions && <div className="flex flex-wrap items-center gap-3">{actions}</div>}
    </div>
  )
}

/**
 * Section heading block: h2 (or h3), lead and a trailing action that wraps under the text on narrow screens.
 * `tone="night"` for the always-dark band. `eyebrow` is accepted for compatibility but never rendered.
 */
export function SectionHead({ id, title, lead, action, className, level = 2, tone = 'default' }: { id?: string; eyebrow?: ReactNode; title: ReactNode; lead?: ReactNode; action?: ReactNode; className?: string; level?: 2 | 3; tone?: 'default' | 'night' }) {
  const Tag = level === 2 ? 'h2' : 'h3'
  const night = tone === 'night'
  return (
    <div className={cn('mb-8 flex flex-wrap items-end justify-between gap-x-6 gap-y-4', className)}>
      <div className="flex max-w-2xl flex-col gap-3">
        <Tag id={id} className={cn('text-xl font-bold text-balance sm:text-2xl', night ? 'text-whitely-50' : 'text-aeblack-800')}>
          {title}
        </Tag>
        {lead && <p className={cn('text-lg text-pretty', night ? 'text-aeblack-200' : 'text-aeblack-600')}>{lead}</p>}
      </div>
      {action && <div className="flex shrink-0 flex-wrap items-center gap-3">{action}</div>}
    </div>
  )
}

export function SectionTitle({ children, className, level = 2 }: { children: ReactNode; className?: string; level?: 2 | 3 }) {
  const Tag = level === 2 ? 'h2' : 'h3'
  return <Tag className={cn('mb-4 text-xl font-bold text-aeblack-800', className)}>{children}</Tag>
}

export function DescriptionList({ items, columns = 2, className }: { items: Array<{ term: ReactNode; value: ReactNode; key?: string }>; columns?: 1 | 2 | 3; className?: string }) {
  const cols = columns === 1 ? '' : columns === 2 ? 'sm:grid-cols-2' : 'sm:grid-cols-2 lg:grid-cols-3'
  return (
    <dl className={cn('grid gap-x-6 gap-y-4', cols, className)}>
      {items.map((it, i) => (
        <div key={it.key ?? i} className="min-w-0">
          <dt className="text-sm text-aeblack-500">{it.term}</dt>
          <dd className="mt-0.5 break-words font-medium text-aeblack-800">{it.value}</dd>
        </div>
      ))}
    </dl>
  )
}

/** Loading indicator: AEGOV progress in its indeterminate state (no value). */
export function LoadingState({ label }: { label?: string }) {
  const t = useUiStrings()
  const text = label ?? t('loading')
  return (
    <div role="status" className="mx-auto flex max-w-sm flex-col gap-3 py-16 text-center text-aeblack-600">
      <AegovProgress label={text} />
      <span>{text}</span>
    </div>
  )
}

/** Empty / not-found / error state: large duotone icon, message, actions. `titleAs="h1"` when it is the page's only heading. */
export function EmptyState({ title, children, actions, icon, titleAs: Title = 'p' }: { title: ReactNode; children?: ReactNode; actions?: ReactNode; icon?: ReactNode; titleAs?: 'p' | 'h1' | 'h2' }) {
  return (
    <div className="flex flex-col items-center gap-3 rounded-xl border border-aeblack-100 bg-whitely-50 px-6 py-12 text-center enter sm:py-16">
      {icon && <span className="mb-1 grid size-16 place-items-center rounded-xl bg-primary-50 text-primary-700">{icon}</span>}
      <Title className={Title === 'h1' ? 'text-xl font-bold text-balance text-aeblack-800' : 'text-lg font-semibold text-aeblack-800'}>{title}</Title>
      {children && <div className="max-w-prose text-aeblack-600">{children}</div>}
      {actions && <div className="mt-2 flex flex-wrap justify-center gap-3">{actions}</div>}
    </div>
  )
}
