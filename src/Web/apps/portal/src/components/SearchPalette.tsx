import { AegovButton, AegovInput, AegovModal } from '@aegov/designsystem-react'
import { useLocale, type ServiceSummary, type Topic } from '@dsp/shared'
import { AccessibilityIcon, ArrowEndIcon, BellIcon, ClockIcon, HomeIcon, ListChecksIcon, SearchIcon, ShieldIcon, SquaresIcon, TrayIcon, cn, type IconProps } from '@dsp/ui'
import { Fragment, useCallback, useEffect, useMemo, useRef, useState, type ComponentType, type ReactNode } from 'react'
import { useAuth } from 'react-oidc-context'
import { useNavigate } from 'react-router'
import { useServiceFormat } from '../catalog/format'
import { useServiceQuery, useTopicQuery } from '../catalog/hooks'
import { matchRanges, normalize, tokenize } from '../lib/searchText'
import { TopicIcon } from './TopicIcon'

const RECENT_KEY = 'dsp.portal.recentSearches'
const MAX_RECENT = 5
const MAX_SERVICES = 8
const MAX_TOPICS = 5

type Kind = 'service' | 'topic' | 'page' | 'search' | 'recent'
interface Option {
  id: string
  kind: Kind
  label: string
  sub?: string
  href: string
  icon: ReactNode
  /** Text whose matches are highlighted (the label by default). */
  highlight?: boolean
}
interface Group {
  id: string
  title?: string
  options: Option[]
  action?: ReactNode
}

function readRecent(): string[] {
  try {
    const raw = JSON.parse(window.localStorage.getItem(RECENT_KEY) ?? '[]') as unknown
    return Array.isArray(raw) ? raw.filter((x): x is string => typeof x === 'string').slice(0, MAX_RECENT) : []
  } catch {
    return []
  }
}
function writeRecent(list: string[]) {
  try {
    window.localStorage.setItem(RECENT_KEY, JSON.stringify(list.slice(0, MAX_RECENT)))
  } catch {
    // storage unavailable: recent searches are a convenience only
  }
}

/** Highlights the matched parts of `text` (same normalisation as the search). */
function Highlight({ text, tokens }: { text: string; tokens: string[] }) {
  const ranges = matchRanges(text, tokens)
  if (!ranges.length) return <>{text}</>
  const parts: ReactNode[] = []
  let at = 0
  ranges.forEach(([s, e], i) => {
    if (s > at) parts.push(text.slice(at, s))
    parts.push(
      <mark key={i} className="rounded-sm bg-primary-50 font-semibold text-primary-800">
        {text.slice(s, e)}
      </mark>,
    )
    at = e
  })
  if (at < text.length) parts.push(text.slice(at))
  return <>{parts}</>
}

/**
 * Site search as a command palette (AEGOV modal): WAI-ARIA combobox + listbox. Services and topics are searched on
 * the server (synonyms, spacing variants, both languages); site pages are matched locally.
 * Open with the header button, Ctrl/⌘ + K or "/".
 */
export function SearchPalette({ open, onClose }: { open: boolean; onClose: () => void }) {
  const { t, l } = useLocale()
  const navigate = useNavigate()
  const auth = useAuth()
  const suggestions = useServiceQuery({ filters: { isMostRequested: ['true'] }, sort: ['name'], pageSize: 5 })
  const { feeText } = useServiceFormat()
  const [query, setQuery] = useState('')
  const [active, setActive] = useState(0)
  const [recent, setRecent] = useState<string[]>(() => readRecent())
  const inputHost = useRef<HTMLAegovInputElement>(null)
  const listbox = useRef<HTMLDivElement>(null)
  const tokens = useMemo(() => tokenize(query), [query])
  const q = query.trim()
  // The server searches (synonyms, spacing variants, both languages); typing is debounced.
  const [searched, setSearched] = useState('')
  useEffect(() => {
    const timer = window.setTimeout(() => setSearched(q), 200)
    return () => window.clearTimeout(timer)
  }, [q])
  const serviceHits = useServiceQuery({ q: searched, pageSize: MAX_SERVICES }, searched.length > 0)
  const topicHits = useTopicQuery({ q: searched, pageSize: MAX_TOPICS }, searched.length > 0)

  const pages = useMemo(
    () =>
      [
        { id: 'home', label: t('nav.home'), href: '/', Icon: HomeIcon },
        { id: 'services', label: t('nav.allServices'), href: '/services', Icon: SquaresIcon },
        ...(auth.isAuthenticated
          ? [
              { id: 'applications', label: t('nav.myApplications'), href: '/applications', Icon: TrayIcon },
              { id: 'notifications', label: t('nav.notifications'), href: '/notifications', Icon: BellIcon },
            ]
          : []),
        { id: 'accessibility', label: t('legal.accessibilityTitle'), href: '/accessibility', Icon: AccessibilityIcon },
        { id: 'privacy', label: t('legal.privacyTitle'), href: '/privacy', Icon: ShieldIcon },
        { id: 'terms', label: t('legal.termsTitle'), href: '/terms', Icon: ListChecksIcon },
        { id: 'sitemap', label: t('legal.sitemap'), href: '/sitemap', Icon: ListChecksIcon },
      ] as Array<{ id: string; label: string; href: string; Icon: ComponentType<IconProps> }>,
    [t, auth.isAuthenticated],
  )

  const serviceOption = useCallback(
    (s: ServiceSummary): Option => ({
      id: `svc-${s.id}`,
      kind: 'service',
      label: l(s.name),
      sub: [l(s.topic.name), feeText(s.feeSummary)].filter(Boolean).join(' · '),
      href: `/services/${s.slug}`,
      icon: <TopicIcon icon={s.icon} className="size-5" />,
      highlight: true,
    }),
    [l, feeText],
  )

  const groups = useMemo<Group[]>(() => {
    if (!tokens.length) {
      const most = suggestions.data?.items ?? []
      return [
        ...(recent.length
          ? [{ id: 'recent', title: t('palette.recent'), options: recent.map((r, i) => ({ id: `recent-${i}`, kind: 'recent' as const, label: r, href: `/services?q=${encodeURIComponent(r)}`, icon: <ClockIcon className="size-5" /> })) }]
          : []),
        { id: 'popular', title: t('palette.mostRequested'), options: most.map(serviceOption) },
        { id: 'pages', title: t('palette.pages'), options: pages.slice(0, 4).map((p) => ({ id: `page-${p.id}`, kind: 'page' as const, label: p.label, href: p.href, icon: <p.Icon className="size-5" /> })) },
      ].filter((g) => g.options.length)
    }
    const matchedServices = (serviceHits.data?.items ?? []).map(serviceOption)
    const matchedTopics = (topicHits.data?.items ?? [])
      .map((tp: Topic) => ({ id: `topic-${tp.slug}`, kind: 'topic' as const, label: l(tp.name), sub: t('palette.topicCount', { count: tp.serviceCount }), href: `/services?f.topic=${encodeURIComponent(tp.slug)}`, icon: <TopicIcon icon={tp.icon} className="size-5" />, highlight: true }))
    const matchedPages = pages
      .filter((p) => tokens.every((tk) => normalize(p.label).includes(tk)))
      .map((p) => ({ id: `page-${p.id}`, kind: 'page' as const, label: p.label, href: p.href, icon: <p.Icon className="size-5" />, highlight: true }))
    return [
      { id: 'services', title: t('palette.services'), options: matchedServices },
      { id: 'topics', title: t('palette.topics'), options: matchedTopics },
      { id: 'pages', title: t('palette.pages'), options: matchedPages },
      { id: 'search', options: [{ id: 'search-all', kind: 'search' as const, label: t('palette.searchAll', { q }), href: `/services?q=${encodeURIComponent(q)}`, icon: <SearchIcon className="size-5" /> }] },
    ].filter((g) => g.options.length)
  }, [suggestions.data, serviceHits.data, topicHits.data, tokens, recent, pages, serviceOption, t, l, q])

  const options = useMemo(() => groups.flatMap((g) => g.options), [groups])
  const resultCount = tokens.length ? options.filter((o) => o.kind !== 'search').length : 0
  const current = options.length ? Math.min(active, options.length - 1) : -1
  const optionId = (o: Option) => `palette-opt-${o.id}`

  // Reset when (re)opened.
  useEffect(() => {
    if (!open) return
    setQuery('')
    setActive(0)
    setRecent(readRecent())
  }, [open])

  // Combobox wiring on the AEGOV input's inner input element (it lives in a shadow root, so the ARIA relations use
  // element reflection — IDREFs can't cross shadow boundaries).
  useEffect(() => {
    if (!open) return
    let frame = 0
    const wire = () => {
      const input = inputHost.current?.shadowRoot?.querySelector('input')
      if (!input || !listbox.current) {
        frame = requestAnimationFrame(wire)
        return
      }
      input.setAttribute('role', 'combobox')
      input.setAttribute('aria-autocomplete', 'list')
      input.setAttribute('aria-expanded', options.length ? 'true' : 'false')
      input.setAttribute('autocomplete', 'off')
      const el = input as HTMLInputElement & { ariaControlsElements?: Element[] | null; ariaActiveDescendantElement?: Element | null }
      el.ariaControlsElements = [listbox.current]
      const activeEl = current >= 0 ? document.getElementById(optionId(options[current])) : null
      el.ariaActiveDescendantElement = activeEl
      activeEl?.scrollIntoView({ block: 'nearest' })
    }
    wire()
    return () => cancelAnimationFrame(frame)
  }, [open, options, current])

  const focusInput = () => {
    const tryFocus = (n: number) => {
      const input = inputHost.current?.shadowRoot?.querySelector('input')
      if (input) input.focus()
      else if (n < 20) window.setTimeout(() => tryFocus(n + 1), 30)
    }
    tryFocus(0)
  }

  const choose = (o: Option | undefined) => {
    if (!o) return
    const remember = o.kind === 'recent' ? o.label : q
    if (remember) {
      const next = [remember, ...recent.filter((r) => normalize(r) !== normalize(remember))].slice(0, MAX_RECENT)
      setRecent(next)
      writeRecent(next)
    }
    onClose()
    navigate(o.href)
  }

  const onKeyDown = (e: React.KeyboardEvent) => {
    if (!options.length) return
    const last = options.length - 1
    switch (e.key) {
      case 'ArrowDown':
        e.preventDefault()
        setActive(current >= last ? 0 : current + 1)
        break
      case 'ArrowUp':
        e.preventDefault()
        setActive(current <= 0 ? last : current - 1)
        break
      case 'Home':
        e.preventDefault()
        setActive(0)
        break
      case 'End':
        e.preventDefault()
        setActive(last)
        break
      case 'Enter':
        e.preventDefault()
        choose(options[current])
        break
    }
  }

  return (
    <AegovModal isOpen={open} label={t('palette.title')} size="lg" position="top" onAegovModalOpen={focusInput} onAegovModalClose={onClose}>
      <div className="flex max-h-palette flex-col gap-3" onKeyDown={onKeyDown}>
        <div className="flex items-center gap-2">
          <AegovInput
            ref={inputHost}
            fieldId="palette-input"
            type="search"
            size="lg"
            className="min-w-0 flex-1"
            value={query}
            placeholder={t('palette.placeholder')}
            aria-label={t('palette.title')}
            onAegovInputValue={(e) => {
              setQuery(e.detail.value)
              setActive(0)
            }}
            onAegovInputChange={(e) => setQuery(e.detail.value)}
          >
            <SearchIcon slot="icon-start" className="size-5 text-primary-700" />
          </AegovInput>
          {/* Text, not a second ✕: the ✕ inside the search input clears the query; this closes the palette. */}
          <AegovButton appearance="link" variant="neutral-max" size="sm" aria-label={t('palette.close')} onAegovButtonClick={onClose}>
            {t('palette.closeShort')}
          </AegovButton>
        </div>
        <p className="sr-only" aria-live="polite">
          {tokens.length ? (resultCount ? t('palette.results', { count: resultCount }) : t('palette.noResults', { q })) : ''}
        </p>
        <div ref={listbox} id="palette-listbox" role="listbox" aria-label={t('palette.title')} className="-mx-2 min-h-0 flex-1 overflow-y-auto overscroll-contain px-2 pb-1">
          {tokens.length > 0 && resultCount === 0 && <p className="px-3 py-4 text-aeblack-600">{t('palette.noResults', { q })}</p>}
          {groups.map((g) => (
            <div key={g.id} role="group" aria-labelledby={g.title ? `palette-g-${g.id}` : undefined} className="py-1.5">
              {g.title && (
                <div className="flex items-center justify-between gap-2 px-3 pt-1 pb-1.5">
                  <span id={`palette-g-${g.id}`} className="text-sm font-semibold text-aeblack-500">
                    {g.title}
                  </span>
                  {g.id === 'recent' && (
                    <AegovButton
                      appearance="link"
                      variant="neutral-max"
                      size="sm"
                      onAegovButtonClick={() => {
                        setRecent([])
                        writeRecent([])
                        focusInput()
                      }}
                    >
                      {t('palette.clearRecent')}
                    </AegovButton>
                  )}
                </div>
              )}
              {g.options.map((o) => {
                const index = options.indexOf(o)
                const selected = index === current
                return (
                  <Fragment key={o.id}>
                    {/* Options are activated from the combobox (Enter) or by pointer; they are not tab stops. */}
                    {/* oxlint-disable-next-line jsx-a11y/click-events-have-key-events */}
                    <div
                      id={optionId(o)}
                      role="option"
                      aria-selected={selected}
                      className={cn(
                        'flex min-h-12 cursor-pointer items-center gap-3 rounded-lg px-3 py-2 text-aeblack-800',
                        selected ? 'bg-whitely-200 outline-1 outline-aeblack-200' : 'hover:bg-whitely-200',
                        o.kind === 'search' && 'font-semibold',
                      )}
                      onMouseMove={() => index !== current && setActive(index)}
                      onMouseDown={(e) => e.preventDefault()}
                      onClick={() => choose(o)}
                    >
                      <span aria-hidden="true" className={cn('grid size-9 shrink-0 place-items-center rounded-lg', o.kind === 'search' ? 'bg-primary-100 text-primary-800' : 'bg-primary-50 text-primary-700')}>
                        {o.icon}
                      </span>
                      <span className="flex min-w-0 flex-1 flex-col">
                        <span className="truncate">{o.highlight ? <Highlight text={o.label} tokens={tokens} /> : o.label}</span>
                        {o.sub && <span className="truncate text-sm text-aeblack-500">{o.sub}</span>}
                      </span>
                      <ArrowEndIcon aria-hidden="true" className={cn('size-4 shrink-0 text-aeblack-500 rtl:-scale-x-100', !selected && 'opacity-0')} />
                    </div>
                  </Fragment>
                )
              })}
            </div>
          ))}
        </div>
        <p className="hidden border-t border-aeblack-100 pt-3 text-xs text-aeblack-500 sm:block">{t('palette.hint')}</p>
      </div>
    </AegovModal>
  )
}

/** Header trigger: "Search" + shortcut hint on desktop, icon-only below sm. Opens the palette. */
export function SearchButton({ onOpen, compact, field }: { onOpen: () => void; compact?: boolean; field?: boolean }) {
  const { t } = useLocale()
  const mac = typeof navigator !== 'undefined' && /Mac|iPhone|iPad/.test(navigator.platform)
  const kbd = (
    <kbd dir="ltr" className="ms-auto rounded border border-aeblack-200 px-1.5 font-inter text-xs text-aeblack-500">
      {mac ? '⌘K' : 'Ctrl K'}
    </kbd>
  )
  if (field) {
    // Header search: a field-shaped trigger that fills the header's search slot (AEGOV sizes it like a search input).
    return (
      <AegovButton className="search-field" appearance="outline" variant="neutral-min" isFull isBold={false} aria-keyshortcuts={mac ? 'Meta+K' : 'Control+K'} onAegovButtonClick={onOpen}>
        <SearchIcon className="size-5 shrink-0 text-primary-700" />
        <span className="truncate text-aeblack-500">{t('palette.placeholder')}</span>
        {kbd}
      </AegovButton>
    )
  }
  return (
    <AegovButton appearance="outline" variant="neutral-max" size="sm" isIcon={compact} aria-label={compact ? t('palette.open') : undefined} aria-keyshortcuts={mac ? 'Meta+K' : 'Control+K'} onAegovButtonClick={onOpen}>
      <SearchIcon className="size-5" />
      {!compact && (
        <>
          <span>{t('palette.button')}</span>
          <span className="ms-2">{kbd}</span>
        </>
      )}
    </AegovButton>
  )
}
