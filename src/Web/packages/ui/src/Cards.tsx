import { AegovCard } from '@aegov/designsystem-react'
import type { ComponentType, ReactNode } from 'react'
import { useEffect, useRef } from 'react'
import { ArrowEndIcon, type IconProps } from './icons'
import { cn } from './utils'

/*
 * The portal's content containers, all built on the AEGOV card: a white card with a 1px neutral border, no
 * shadow. Pages compose these and never hand-roll a bordered or shadowed box. Gold (the AEGOV primary ramp)
 * marks only what the citizen must act on.
 */

type Icon = ComponentType<IconProps>

export type Tone = 'primary' | 'info' | 'success' | 'warning' | 'danger' | 'neutral'

const toneClass: Record<Tone, string> = {
  primary: 'bg-primary-50 text-primary-700',
  info: 'bg-info-soft text-info',
  success: 'bg-success-soft text-success',
  warning: 'bg-warning-soft text-warning',
  danger: 'bg-danger-soft text-danger',
  neutral: 'bg-aeblack-50 text-aeblack-700',
}

/**
 * Square tinted chip holding one icon, used before a heading, a fact or a row. Decorative: hidden from assistive tech.
 * `tone` follows a status (a notification's kind); the text next to it always states the status too, never colour alone.
 */
export function IconTile({ icon: Glyph, size = 'md', tone = 'primary', weight, className }: { icon: Icon; size?: 'sm' | 'md'; tone?: Tone; weight?: IconProps['weight']; className?: string }) {
  return (
    <span aria-hidden="true" className={cn('grid shrink-0 place-items-center rounded-lg', toneClass[tone], size === 'sm' ? 'size-8' : 'size-10', className)}>
      <Glyph className={size === 'sm' ? 'size-4' : 'size-5'} weight={weight} />
    </span>
  )
}

/**
 * Plain card container (no heading). Use for forms, asides and any grouped content; prefer `Panel` when the
 * group has a title.
 */
export function Surface({ children, className, as: Tag = 'div', tone }: { children: ReactNode; className?: string; as?: 'div' | 'section' | 'article' | 'aside'; tone?: 'action' }) {
  return (
    <AegovCard appearance="solid" variant={tone === 'action' ? 'primary' : 'neutral-min'} borderWidth={1} size="lg" className="enter block">
      <Tag className={className}>{children}</Tag>
    </AegovCard>
  )
}

/** A titled section in a card: h2 (or h3) with an optional icon tile and a trailing action. */
export function Panel({ title, id, icon, action, level = 2, children, className }: { title?: ReactNode; id?: string; icon?: Icon; action?: ReactNode; level?: 2 | 3; children: ReactNode; className?: string }) {
  const Heading = level === 2 ? 'h2' : 'h3'
  return (
    <AegovCard appearance="solid" variant="neutral-min" borderWidth={1} size="lg" className={cn('enter block', className)}>
      <section aria-labelledby={title ? id : undefined}>
        {title && (
          <div className="mb-5 flex flex-wrap items-center justify-between gap-3">
            <Heading id={id} className="flex scroll-mt-40 items-center gap-3 text-xl font-bold text-aeblack-800">
              {icon && <IconTile icon={icon} />}
              {title}
            </Heading>
            {action}
          </div>
        )}
        {children}
      </section>
    </AegovCard>
  )
}

/**
 * Row of key facts at the top of a detail page: 2 to 4 `Fact`s in one row on desktop. On phones two per row,
 * the first (the most important fact, e.g. the next step) across the full width, so the facts stay compact.
 */
export function FactGrid({ children, className }: { children: ReactNode; className?: string }) {
  return <div className={cn('stagger-children grid grid-cols-2 gap-3 *:first:col-span-2 sm:grid-cols-[repeat(auto-fit,minmax(13rem,1fr))] sm:gap-4 sm:*:first:col-span-1', className)}>{children}</div>
}

/**
 * One key fact: muted label over a short, bold answer. `tone="action"` (gold border) when the citizen owes something.
 * When the answer changes in place (e.g. after paying), it fades back in so the change is noticed; text answers do
 * this on their own, composite answers pass `valueKey`.
 */
export function Fact({ label, icon: Glyph, children, tone, valueKey }: { label: ReactNode; icon?: Icon; children: ReactNode; tone?: 'action'; valueKey?: string }) {
  const key = valueKey ?? (typeof children === 'string' || typeof children === 'number' ? String(children) : undefined)
  const mounted = useRef(false)
  useEffect(() => {
    mounted.current = true
  }, [])
  return (
    // aegov-card moves its children into its own inner element, so React must never add or remove direct children of the
    // card: one stable wrapper, and the keyed value (re-mounted when it changes, for the swap-in) lives inside it.
    <AegovCard appearance="solid" variant={tone === 'action' ? 'primary' : 'neutral-min'} borderWidth={1} className="enter block">
      <div>
        <p className="flex items-center gap-2 text-sm text-aeblack-500">
          {Glyph && <Glyph aria-hidden="true" className="size-4 shrink-0 text-primary-700" />}
          {label}
        </p>
        <div key={key} className={cn('mt-1.5 text-lg leading-snug font-bold text-aeblack-800 tabular-nums', mounted.current && key !== undefined && 'swap-in')}>
          {children}
        </div>
      </div>
    </AegovCard>
  )
}

/**
 * The one thing the citizen owes on a page (pay, correct, sign), stated once: gold-bordered card with the
 * page's single primary action. AEGOV callouts recolour their slotted buttons, so owed actions use this instead.
 */
export function ActionCard({ id = 'owed-action', icon, title, children, action }: { id?: string; icon: Icon; title: ReactNode; children?: ReactNode; action?: ReactNode }) {
  return (
    <AegovCard appearance="solid" variant="primary" borderWidth={1} size="lg" className="enter block">
      <section aria-labelledby={id} className="flex flex-col gap-5 sm:flex-row sm:items-center sm:justify-between">
        <div className="flex min-w-0 gap-4">
          <IconTile icon={icon} className="bg-primary-100 text-primary-800" />
          <div className="min-w-0">
            <h2 id={id} className="scroll-mt-40 text-lg font-bold text-aeblack-800">{title}</h2>
            {children && <div className="mt-1 text-aeblack-700">{children}</div>}
          </div>
        </div>
        {action && <div className="shrink-0">{action}</div>}
      </section>
    </AegovCard>
  )
}

/**
 * A card that is one link: service cards, topic tiles, "pages that might help", dashboard shortcuts. The title link
 * is stretched over the whole card (one tab stop, one accessible name). Hover changes the border (AEGOV
 * `hover="standard"`) and nudges the arrow toward the reading direction. Keyboard focus rings the whole card.
 * `meta` sits under the text (fee, time); `badge` sits above the title. Pass `onClick` instead of `href` when choosing
 * the card acts in place (picking an option in a dialog): the title becomes a button.
 */
export function LinkCard({ href, onClick, title, children, icon, meta, badge, level = 3, size = 'lg', external, className }: {
  href?: string
  onClick?: () => void
  title: ReactNode
  children?: ReactNode
  icon?: Icon
  meta?: ReactNode
  badge?: ReactNode
  level?: 2 | 3 | 4
  size?: 'sm' | 'lg'
  external?: boolean
  className?: string
}) {
  const Heading = `h${level}` as 'h2' | 'h3' | 'h4'
  const titleClass = "text-aeblack-800 no-underline outline-none after:absolute after:inset-0 after:z-10 after:content-[''] group-hover:text-primary-800"
  const title_ = (
    <Heading className={cn('font-bold text-aeblack-800', size === 'sm' ? 'text-base' : 'text-lg leading-snug')}>
      {onClick ? (
        <button type="button" onClick={onClick} className={cn(titleClass, 'cursor-pointer text-start font-bold')}>
          {title}
        </button>
      ) : (
        <a href={href} {...(external ? { target: '_blank', rel: 'noopener noreferrer' } : {})} className={titleClass}>
          {title}
        </a>
      )}
    </Heading>
  )
  const arrow = (
    <ArrowEndIcon aria-hidden="true" className="size-5 shrink-0 text-aeblack-400 transition-transform duration-200 ease-out group-hover:text-primary-700 motion-safe:group-hover:translate-x-1 motion-safe:rtl:group-hover:-translate-x-1" />
  )
  return (
    <AegovCard appearance="solid" variant="neutral-min" borderWidth={1} size={size} hover="standard" className={cn('enter group relative block h-full rounded-xl focus-within:outline-2 focus-within:outline-offset-2 focus-within:outline-primary-600', className)}>
      {size === 'lg' ? (
        // Large cards sit in grids of 3 to 4: the icon and arrow share a top row so the title gets the full width.
        <div className="flex h-full flex-col gap-1.5">
          {(icon || badge) && (
            <div className="mb-3 flex items-center gap-3">
              {icon && <IconTile icon={icon} />}
              {badge}
              <span className="flex-1" />
              {arrow}
            </div>
          )}
          {title_}
          {children && <div className="text-aeblack-600">{children}</div>}
          {meta && <div className="mt-auto pt-3 text-sm text-aeblack-500">{meta}</div>}
          {!icon && !badge && <div className="mt-3 flex justify-end">{arrow}</div>}
        </div>
      ) : (
        <div className="flex h-full items-start gap-3">
          {icon && <IconTile icon={icon} size="sm" />}
          <div className="flex min-w-0 flex-1 flex-col gap-1.5">
            {badge && <div className="mb-1">{badge}</div>}
            {title_}
            {children && <div className="text-aeblack-600">{children}</div>}
            {meta && <div className="mt-auto pt-2 text-sm text-aeblack-500">{meta}</div>}
          </div>
          {arrow}
        </div>
      )}
    </AegovCard>
  )
}

/**
 * One link inside a panel: icon tile, a muted label over the value, and an arrow ("Required documents / 1 document to
 * prepare", a contact channel). The whole row is the target; hover tints it. Use `LinkCard` when the link stands alone.
 */
export function LinkRow({ href, icon, label, value, external, className }: { href: string; icon: Icon; label?: ReactNode; value: ReactNode; external?: boolean; className?: string }) {
  return (
    <a
      href={href}
      {...(external ? { target: '_blank', rel: 'noopener noreferrer' } : {})}
      className={cn('group -mx-3 flex min-h-12 items-center gap-3 rounded-lg px-3 py-2 text-aeblack-800 no-underline transition-colors duration-150 hover:bg-whitely-200 focus-visible:outline-2 focus-visible:outline-primary-600', className)}
    >
      <IconTile icon={icon} size="sm" />
      <span className="min-w-0 flex-1">
        {label && <span className="block text-sm text-aeblack-500">{label}</span>}
        <span className="block font-semibold break-words">{value}</span>
      </span>
      <ArrowEndIcon aria-hidden="true" className="size-5 shrink-0 text-aeblack-400 transition-transform duration-200 ease-out group-hover:text-primary-700 motion-safe:group-hover:translate-x-0.5 motion-safe:rtl:group-hover:-translate-x-0.5" />
    </a>
  )
}

/** A quiet grey box for content inside a card (a total, a progress summary, a code sample). Never a card in a card. */
export function Inset({ children, className }: { children: ReactNode; className?: string }) {
  return <div className={cn('rounded-lg bg-whitely-200 p-4', className)}>{children}</div>
}

/** Quiet inline note for an empty sub-list inside a panel ("No documents uploaded."). Full-page empties use `EmptyState`. */
export function InlineEmpty({ icon, children }: { icon: Icon; children: ReactNode }) {
  return (
    <p className="flex items-center gap-3 rounded-lg bg-whitely-200 p-4 text-aeblack-600">
      <IconTile icon={icon} className="border border-aeblack-100 bg-whitely-50" />
      {children}
    </p>
  )
}
