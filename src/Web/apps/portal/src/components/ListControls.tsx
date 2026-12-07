import { AegovButton, AegovButtonGroup, AegovFormField, AegovInput, AegovLabel, AegovPagination, AegovSelect, AegovSelectOption } from '@aegov/designsystem-react'
import { activeFilterCount, useLocale, type FacetValue, type ServerList } from '@dsp/shared'
import { CloseIcon, SearchIcon, cn } from '@dsp/ui'
import { useState, type ReactNode } from 'react'

/*
 * Portal presentation of the shared server-side lists (useServerList): AEGOV search, sort, facet filters with counts,
 * active-filter chips with "Clear all", a live result count and AEGOV pagination. Every portal list uses these, so
 * search, filtering, sorting and paging look and behave the same everywhere.
 */

export type FilterOption = { value: string; label: string }

const countFor = (facets: FacetValue[] | undefined, value: string) => facets?.find((f) => f.value.toLowerCase() === value.toLowerCase())?.count

/** Search box bound to the list (debounced by the hook). */
export function ListSearch<T>({ list, label, placeholder, id }: { list: ServerList<T>; label: string; placeholder?: string; id: string }) {
  return (
    <form role="search" aria-label={label} onSubmit={(e) => e.preventDefault()} className="min-w-0 flex-1">
      <AegovInput fieldId={id} type="search" size="lg" value={list.search} placeholder={placeholder ?? label} aria-label={label} onAegovInputChange={(e) => list.setSearch(e.detail.value)}>
        <SearchIcon slot="icon-start" className="size-5 text-primary-700" />
      </AegovInput>
    </form>
  )
}

/** Sort select: each option is a sort expression ("name", "-issuedAt"). */
export function ListSort<T>({ list, options, id }: { list: ServerList<T>; options: Array<{ value: string; label: string }>; id: string }) {
  const { t } = useLocale()
  const current = list.query.sort.join(',') || options[0]?.value
  // AEGOV's select splits its value on commas (multi-select), so a multi-key sort travels with '|' instead.
  const enc = (v = '') => v.replaceAll(',', '|')
  return (
    <AegovFormField fieldId={id} className="min-w-60">
      <AegovLabel htmlFor={id}>{t('lists.sortBy')}</AegovLabel>
      {/* Large, like the search box it sits beside, so the two controls share one height. */}
      <AegovSelect
        appearance="listbox"
        fieldId={id}
        size="lg"
        value={enc(current)}
        onAegovSelectChange={(e) => {
          const v = String(e.detail.value ?? '').replaceAll('|', ',')
          if (v && v !== current) list.setQuery({ sort: v.split(',') })
        }}
      >
        {options.map((o) => (
          <AegovSelectOption key={o.value} value={enc(o.value)}>
            {o.label}
          </AegovSelectOption>
        ))}
      </AegovSelect>
    </AegovFormField>
  )
}

/**
 * A filter as chips with facet counts (several values may be chosen; OR within the field). Long lists show the first
 * `visible` options and a "More" toggle; chosen values always stay visible.
 */
export function FacetFilter<T>({ list, field, label, options, visible = 6, single }: { list: ServerList<T>; field: string; label: string; options: FilterOption[]; visible?: number; single?: boolean }) {
  const { t, formatNumber } = useLocale()
  const [expanded, setExpanded] = useState(false)
  const chosen = list.query.filters[field] ?? []
  const facets = list.data?.facets?.[field]
  // With counts from the server, values that match come first (most results first) and values with none go last,
  // so the relevant choices are visible even when the list is collapsed. Chosen values always stay visible.
  const ordered = facets
    ? options
        .map((o, index) => ({ o, index, count: countFor(facets, o.value) ?? 0 }))
        .sort((a, b) => (b.count > 0 ? 1 : 0) - (a.count > 0 ? 1 : 0) || b.count - a.count || a.index - b.index)
        .map((x) => x.o)
    : options
  const shown = expanded ? ordered : ordered.filter((o, i) => i < visible || chosen.includes(o.value))
  const toggle = (value: string) => {
    const next = chosen.includes(value) ? chosen.filter((v) => v !== value) : single ? [value] : [...chosen, value]
    list.setQuery({ filters: { ...list.query.filters, [field]: next } })
  }
  const id = `filter-${field}`
  return (
    <div role="group" aria-labelledby={`${id}-label`}>
      <p id={`${id}-label`} className="mb-2.5 text-sm font-semibold text-aeblack-800">
        {label}
      </p>
      <ul className="flex flex-wrap gap-2">
        {shown.map((o) => {
          const selected = chosen.includes(o.value)
          const count = facets ? (countFor(facets, o.value) ?? 0) : undefined
          return (
            <li key={o.value}>
              <AegovButton className="chip min-h-11" size="sm" appearance={selected ? 'solid' : 'soft'} variant={selected ? 'primary' : 'neutral-max'} isBold={selected} aria-pressed={selected ? 'true' : 'false'} onAegovButtonClick={() => toggle(o.value)}>
                {o.label}
                {count !== undefined && (
                  <>
                    <span className="sr-only">, </span>
                    <span className={selected ? 'opacity-80' : 'text-aeblack-500'}>{t('lists.count', { count, n: formatNumber(count) })}</span>
                  </>
                )}
              </AegovButton>
            </li>
          )
        })}
        {options.length > visible && (
          <li>
            <AegovButton className="min-h-11" size="sm" appearance="link" variant="neutral-max" aria-expanded={expanded ? 'true' : 'false'} onAegovButtonClick={() => setExpanded((v) => !v)}>
              {expanded ? t('lists.fewer') : t('lists.more', { count: options.length - visible })}
            </AegovButton>
          </li>
        )}
      </ul>
    </div>
  )
}

/** A single-choice filter as an AEGOV segmented control ("All" + options), e.g. who a service is for. */
export function SegmentedFilter<T>({ list, field, label, options, allLabel }: { list: ServerList<T>; field: string; label: string; options: FilterOption[]; allLabel: string }) {
  const value = list.query.filters[field]?.[0] ?? ''
  const set = (v: string) => list.setQuery({ filters: { ...list.query.filters, [field]: v ? [v] : [] } })
  const all = [{ value: '', label: allLabel }, ...options]
  return (
    <div>
      <p id={`seg-${field}`} className="mb-2.5 text-sm font-semibold text-aeblack-800">
        {label}
      </p>
      {/* The AEGOV button group never wraps: on narrow screens it scrolls inside its own strip (like scrollable tabs). */}
      <div className="relative max-w-full overflow-x-auto pb-1">
        <AegovButtonGroup role="group" aria-labelledby={`seg-${field}`}>
          {all.map((o) => (
            <AegovButton key={o.value || 'all'} className="min-h-11 whitespace-nowrap" size="sm" appearance={o.value === value ? 'solid' : 'outline'} variant={o.value === value ? 'primary' : 'neutral-min'} aria-pressed={o.value === value ? 'true' : 'false'} onAegovButtonClick={() => set(o.value)}>
              {o.label}
            </AegovButton>
          ))}
        </AegovButtonGroup>
      </div>
    </div>
  )
}

/**
 * Result count (live) and the active filters as removable chips with "Clear all". `labelFor` turns a field value into
 * its display name.
 */
export function ListStatus<T>({ list, labelFor, extra }: { list: ServerList<T>; labelFor: (field: string, value: string) => string; extra?: ReactNode }) {
  const { t, formatNumber } = useLocale()
  const total = list.data?.totalCount
  const chips = [
    ...(list.query.q ? [{ key: 'q', label: `“${list.query.q}”`, remove: () => list.setSearch('') }] : []),
    ...Object.entries(list.query.filters).flatMap(([field, values]) =>
      values.map((v) => ({ key: `${field}:${v}`, label: labelFor(field, v), remove: () => list.setQuery({ filters: { ...list.query.filters, [field]: values.filter((x) => x !== v) } }) })),
    ),
  ]
  const clearAll = () => {
    list.setSearch('')
    list.setQuery({ q: '', filters: {}, ranges: {} })
  }
  return (
    <div className="flex flex-col gap-2.5">
      <div className="flex flex-wrap items-center justify-between gap-x-4 gap-y-2.5">
        <p className="font-semibold text-aeblack-800" aria-live="polite" aria-atomic="true">
          {total === undefined ? t('common.loading') : t('lists.results', { count: total, n: formatNumber(total) })}
        </p>
        {extra}
      </div>
      {(chips.length > 0 || activeFilterCount(list.query) > 0) && (
        <div className="flex flex-wrap items-center gap-2">
          <span className="text-sm text-aeblack-500">{t('lists.activeFilters')}</span>
          <ul className="flex flex-wrap gap-2">
            {chips.map((c) => (
              <li key={c.key} className="motion-safe:animate-in-zoom">
                <AegovButton className="chip min-h-11" appearance="soft" variant="neutral-max" size="sm" aria-label={t('lists.removeFilter', { name: c.label })} onAegovButtonClick={c.remove}>
                  <span className="max-w-48 truncate">{c.label}</span>
                  <CloseIcon className="size-4" />
                </AegovButton>
              </li>
            ))}
          </ul>
          <AegovButton className="min-h-11" appearance="link" variant="neutral-max" size="sm" onAegovButtonClick={clearAll}>
            {t('lists.clearAll')}
          </AegovButton>
        </div>
      )}
    </div>
  )
}

/** AEGOV pagination with "Showing 21–40 of 117"; hidden when everything fits on one page. */
export function ListPagination<T>({ list, className }: { list: ServerList<T>; className?: string }) {
  const { t, formatNumber } = useLocale()
  const data = list.data
  if (!data || data.totalCount <= data.pageSize) return null
  const pages = Math.max(1, Math.ceil(data.totalCount / data.pageSize))
  const from = (data.page - 1) * data.pageSize + 1
  const to = Math.min(data.totalCount, data.page * data.pageSize)
  return (
    <nav aria-label={t('lists.pagination')} className={cn('flex flex-col items-center gap-3 pt-8', className)}>
      <AegovPagination
        pages={pages}
        pageCurrent={data.page}
        countSibling={1}
        countBoundary={1}
        labelPrev={t('lists.previous')}
        labelNext={t('lists.next')}
        onAegovPaginationPageChange={(e) => {
          const page = Number(e.detail)
          if (page && page !== list.query.page) {
            list.setQuery({ page })
            window.scrollTo({ top: 0, behavior: 'smooth' })
          }
        }}
      />
      <p className="text-sm text-aeblack-500">{t('lists.showing', { from: formatNumber(from), to: formatNumber(to), total: formatNumber(data.totalCount) })}</p>
    </nav>
  )
}
