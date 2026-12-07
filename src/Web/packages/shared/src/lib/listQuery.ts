// ---- server-side lists (shared by the back office and the portal) ----
// One contract for every list endpoint (docs/api-contract.md "Lists"):
//   q=<text>  sort=<field>[,-<field>]  page  pageSize  f.<field>=<value> (repeat = OR)  f.<field>.from / .to  facets=<f>[,<f>]
// Response: { items, page, pageSize, totalCount, facets?: { <field>: [{ value, count }] } }.
// This file is pure (no React) so the URL ⇄ query mapping can be unit-tested.

export interface ListRange {
  from?: string
  to?: string
}

export interface ListQuery {
  q: string
  /** Field names, "-" prefix for descending; the first one is the primary sort. */
  sort: string[]
  page: number
  pageSize: number
  /** Field → accepted values (OR within a field, AND across fields). */
  filters: Record<string, string[]>
  ranges: Record<string, ListRange>
  /** Fields to count values for (shown next to filter options). */
  facets: string[]
}

export interface FacetValue {
  value: string
  count: number
}

export interface ListResult<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
  facets?: Record<string, FacetValue[]>
}

export const PAGE_SIZES = [10, 20, 50, 100] as const

export const emptyListQuery: ListQuery = { q: '', sort: [], page: 1, pageSize: 20, filters: {}, ranges: {}, facets: [] }

export function listQuery(defaults: Partial<ListQuery> = {}): ListQuery {
  return { ...emptyListQuery, ...defaults, filters: { ...defaults.filters }, ranges: { ...defaults.ranges }, sort: [...(defaults.sort ?? [])], facets: [...(defaults.facets ?? [])] }
}

/** The request parameters for a list endpoint (array values repeat the parameter). */
export function toListParams(query: ListQuery): Record<string, string | number | string[]> {
  const params: Record<string, string | number | string[]> = { page: query.page, pageSize: query.pageSize }
  if (query.q.trim()) params.q = query.q.trim()
  if (query.sort.length) params.sort = query.sort.join(',')
  for (const [field, values] of Object.entries(query.filters)) if (values.length) params[`f.${field}`] = [...values]
  for (const [field, range] of Object.entries(query.ranges)) {
    if (range.from) params[`f.${field}.from`] = range.from
    if (range.to) params[`f.${field}.to`] = range.to
  }
  if (query.facets.length) params.facets = query.facets.join(',')
  return params
}

const clampSize = (n: number, fallback: number) => (Number.isFinite(n) && n >= 1 ? Math.min(100, Math.floor(n)) : fallback)

/**
 * Reads a list query from the URL. `prefix` lets two lists share one URL (e.g. "t." for a tab's table). Defaults fill
 * whatever the URL does not say; facets always come from the defaults (they are a property of the page, not the URL).
 */
export function fromSearchParams(sp: URLSearchParams, defaults: Partial<ListQuery> = {}, prefix = ''): ListQuery {
  const base = listQuery(defaults)
  const get = (k: string) => sp.get(prefix + k)
  const sort = get('sort')
  const page = Number(get('page') ?? base.page)
  const filters: Record<string, string[]> = {}
  const ranges: Record<string, ListRange> = {}
  let sawFilter = false
  for (const key of new Set(sp.keys())) {
    if (!key.startsWith(`${prefix}f.`)) continue
    sawFilter = true
    const rest = key.slice(prefix.length + 2)
    const range = /^(.+)\.(from|to)$/.exec(rest)
    if (range) ranges[range[1]] = { ...ranges[range[1]], [range[2]]: sp.get(key) ?? undefined }
    else filters[rest] = sp.getAll(key).filter((v) => v !== '')
  }
  // "f.none" marks "the user cleared every filter", so defaults (e.g. a default status) don't come back.
  const cleared = sp.has(`${prefix}f.none`)
  if (cleared) delete filters.none
  return {
    q: get('q') ?? base.q,
    sort: sort !== null ? sort.split(',').filter(Boolean) : base.sort,
    page: Number.isFinite(page) && page >= 1 ? Math.floor(page) : 1,
    pageSize: clampSize(Number(get('pageSize') ?? base.pageSize), base.pageSize),
    filters: sawFilter ? filters : base.filters,
    ranges: sawFilter ? ranges : base.ranges,
    facets: base.facets,
  }
}

const sameList = (a: readonly string[], b: readonly string[]) => a.length === b.length && a.every((v, i) => v === b[i])

function sameFilters(a: ListQuery, b: ListQuery) {
  const keys = new Set([...Object.keys(a.filters), ...Object.keys(b.filters)])
  for (const k of keys) if (!sameList(a.filters[k] ?? [], b.filters[k] ?? [])) return false
  const rangeKeys = new Set([...Object.keys(a.ranges), ...Object.keys(b.ranges)])
  for (const k of rangeKeys) if ((a.ranges[k]?.from ?? '') !== (b.ranges[k]?.from ?? '') || (a.ranges[k]?.to ?? '') !== (b.ranges[k]?.to ?? '')) return false
  return true
}

/**
 * Writes a list query into URL parameters, keeping only what differs from the defaults (short, shareable URLs).
 * Parameters that don't belong to this list (other prefixes, unrelated keys) are kept.
 */
export function toSearchParams(query: ListQuery, current: URLSearchParams, defaults: Partial<ListQuery> = {}, prefix = ''): URLSearchParams {
  const base = listQuery(defaults)
  const next = new URLSearchParams()
  for (const [k, v] of current) {
    const own = k === `${prefix}q` || k === `${prefix}sort` || k === `${prefix}page` || k === `${prefix}pageSize` || k.startsWith(`${prefix}f.`)
    if (!own) next.append(k, v)
  }
  if (query.q.trim() !== base.q) next.set(`${prefix}q`, query.q.trim())
  if (!sameList(query.sort, base.sort)) next.set(`${prefix}sort`, query.sort.join(','))
  if (query.page !== 1) next.set(`${prefix}page`, String(query.page))
  if (query.pageSize !== base.pageSize) next.set(`${prefix}pageSize`, String(query.pageSize))
  if (!sameFilters(query, base)) {
    let any = false
    for (const [field, values] of Object.entries(query.filters)) for (const v of values) (next.append(`${prefix}f.${field}`, v), (any = true))
    for (const [field, range] of Object.entries(query.ranges)) {
      if (range.from) (next.set(`${prefix}f.${field}.from`, range.from), (any = true))
      if (range.to) (next.set(`${prefix}f.${field}.to`, range.to), (any = true))
    }
    if (!any) next.set(`${prefix}f.none`, '')
  }
  return next
}

export type ListQueryPatch = Partial<Omit<ListQuery, 'facets'>>

/**
 * Applies a change. Anything that changes the result set (text, sort, filters, ranges, page size) goes back to page 1;
 * only an explicit page change keeps its page.
 */
export function applyListPatch(prev: ListQuery, patch: ListQueryPatch): ListQuery {
  const next: ListQuery = {
    ...prev,
    ...patch,
    filters: patch.filters ? { ...patch.filters } : prev.filters,
    ranges: patch.ranges ? { ...patch.ranges } : prev.ranges,
  }
  for (const [k, v] of Object.entries(next.filters)) if (!v.length) delete next.filters[k]
  for (const [k, v] of Object.entries(next.ranges)) if (!v.from && !v.to) delete next.ranges[k]
  const resultsChange =
    (patch.q !== undefined && patch.q.trim() !== prev.q.trim()) ||
    (patch.sort !== undefined && !sameList(patch.sort, prev.sort)) ||
    (patch.pageSize !== undefined && patch.pageSize !== prev.pageSize) ||
    ((patch.filters !== undefined || patch.ranges !== undefined) && !sameFilters(next, prev))
  if (resultsChange && patch.page === undefined) next.page = 1
  return next
}

/** Cycles a column's sort: none → ascending → descending → none. Shift-click keeps the other fields (multi-sort). */
export function toggleSort(sort: readonly string[], field: string, multi = false): string[] {
  const current = sort.find((s) => s === field || s === `-${field}`)
  const others = multi ? sort.filter((s) => s !== current) : []
  if (!current) return [...others, field]
  if (current === field) return multi ? sort.map((s) => (s === field ? `-${field}` : s)) : [`-${field}`]
  return others
}

export function sortDirection(sort: readonly string[], field: string): 'ascending' | 'descending' | undefined {
  if (sort.includes(field)) return 'ascending'
  if (sort.includes(`-${field}`)) return 'descending'
  return undefined
}

/** How many filters/ranges the user set (for "Clear all" and the toolbar badge). */
export function activeFilterCount(query: ListQuery): number {
  return Object.values(query.filters).reduce((n, v) => n + v.length, 0) + Object.values(query.ranges).filter((r) => r.from || r.to).length
}
