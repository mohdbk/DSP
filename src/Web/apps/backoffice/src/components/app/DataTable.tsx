import {
  PAGE_SIZES,
  activeFilterCount,
  sortDirection,
  toggleSort,
  useLocale,
  type FacetValue,
  type ListQuery,
  type ServerList,
} from '@/shared'
import {
  ArrowClockwiseIcon,
  CaretDownIcon,
  CaretUpDownIcon,
  CaretUpIcon,
  CheckIcon,
  ColumnsIcon,
  DotsThreeIcon,
  FunnelSimpleIcon,
  MagnifyingGlassIcon,
  XIcon,
  type Icon,
} from '@phosphor-icons/react'
import { useEffect, useId, useMemo, useState, type ReactNode } from 'react'
import { Link } from 'react-router'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Checkbox } from '@/components/ui/checkbox'
import { Command, CommandEmpty, CommandGroup, CommandInput, CommandItem, CommandList, CommandSeparator } from '@/components/ui/command'
import {
  DropdownMenu,
  DropdownMenuCheckboxItem,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuLabel,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import { Input } from '@/components/ui/input'
import { Popover, PopoverContent, PopoverTrigger } from '@/components/ui/popover'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCaption, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { cn } from '@/lib/utils'
import { DataPagination } from './DataPagination'
import { EmptyState } from './Page'
import { ProblemAlert } from './ProblemAlert'

/* ------------------------------------------------------------------ definitions */

export type Breakpoint = 'sm' | 'md' | 'lg' | 'xl' | '2xl'

/** Literal classes so Tailwind keeps them: the column shows from this width up. */
const showFrom: Record<Breakpoint, string> = {
  sm: 'hidden sm:table-cell',
  md: 'hidden md:table-cell',
  lg: 'hidden lg:table-cell',
  xl: 'hidden xl:table-cell',
  '2xl': 'hidden 2xl:table-cell',
}

export interface FilterOption {
  value: string
  label: string
  icon?: Icon
}

export interface FilterDef {
  /** Server field (sent as f.<field>). */
  field: string
  label: string
  kind: 'select' | 'multiSelect' | 'text' | 'dateRange' | 'boolean'
  /** Fixed options; with `facet`, options come from the server's facet counts (labelled by `formatValue`). */
  options?: FilterOption[]
  facet?: boolean
  formatValue?: (value: string) => string
}

export interface DataColumn<T> {
  id: string
  header: ReactNode
  /** Plain-text header for the column menu and screen readers when `header` is not text. */
  label?: string
  cell: (row: T) => ReactNode
  /** Server sort field (true = the column id). */
  sortable?: boolean | string
  className?: string
  headerClassName?: string
  /** Hidden below this width (and offered in the column menu). */
  hideBelow?: Breakpoint
  /** Can be switched off in the column menu (default: true except the first column). */
  hideable?: boolean
  /** Numbers and dates: aligned to the end, tabular figures. */
  numeric?: boolean
}

export interface RowAction {
  label: string
  icon?: Icon
  onSelect?: () => void
  href?: string
  destructive?: boolean
  disabled?: boolean
  /** Shown as the menu's leading group separator. */
  separatorBefore?: boolean
}

export interface DataTableSelection {
  selected: ReadonlySet<string>
  onChange: (next: Set<string>) => void
  /** Rows that cannot be selected (e.g. completed tasks). */
  isSelectable?: (key: string) => boolean
}

export interface DataTableProps<T> {
  /** Stable id: density and hidden columns are remembered per table. */
  id: string
  list: ServerList<T>
  columns: DataColumn<T>[]
  rowKey: (row: T) => string
  /** Accessible table name (rendered as a visually hidden caption). */
  caption: string
  searchLabel?: string
  filters?: FilterDef[]
  rowActions?: (row: T) => RowAction[]
  selection?: DataTableSelection
  /** Rendered at the start of the toolbar (e.g. tabs) and the end (e.g. a primary action). */
  toolbarStart?: ReactNode
  toolbarEnd?: ReactNode
  /** Shown above the table while rows are selected (bulk actions). */
  selectionBar?: ReactNode
  empty: { icon: Icon; title: ReactNode; description?: ReactNode; action?: ReactNode }
  /** Hide the search box (lists that are short by nature). */
  noSearch?: boolean
  rowClassName?: (row: T) => string | undefined
  /**
   * Show the rows as cards (e.g. a media library) instead of a table: `grid` renders the page's rows, and `sortOptions`
   * replace the column headers for sorting. Search, filters, empty states and paging stay the same.
   */
  grid?: (rows: T[]) => ReactNode
  sortOptions?: Array<{ value: string; label: string }>
}

/* ------------------------------------------------------------------ grid sort */

/** Sort choice for card grids, which have no column headers. */
function SortSelect({ options, value, onChange }: { options: Array<{ value: string; label: string }>; value: string; onChange: (value: string) => void }) {
  const { t, dir } = useLocale()
  const labelId = useId()
  return (
    <div className="flex items-center gap-2">
      <span id={labelId} className="text-sm text-muted-foreground">
        {t('dataTable.sortBy')}
      </span>
      <Select dir={dir} value={value} onValueChange={onChange}>
        <SelectTrigger size="sm" className="min-w-36" aria-labelledby={labelId}>
          <SelectValue />
        </SelectTrigger>
        <SelectContent align="end">
          {options.map((o) => (
            <SelectItem key={o.value} value={o.value}>
              {o.label}
            </SelectItem>
          ))}
        </SelectContent>
      </Select>
    </div>
  )
}

/* ------------------------------------------------------------------ remembered view settings */

type Density = 'comfortable' | 'compact'

function useStored<T>(key: string, fallback: T): [T, (v: T) => void] {
  const [value, setValue] = useState<T>(() => {
    try {
      const raw = localStorage.getItem(key)
      return raw ? (JSON.parse(raw) as T) : fallback
    } catch {
      return fallback
    }
  })
  return [
    value,
    (v: T) => {
      setValue(v)
      try {
        localStorage.setItem(key, JSON.stringify(v))
      } catch {
        // storage full or blocked: the setting just isn't remembered
      }
    },
  ]
}

/* ------------------------------------------------------------------ table */

/**
 * The back office's one list component: server-side search, filters (with facet counts), sorting and paging; the query
 * lives in the URL (useServerList). Rows keep their previous page while the next loads, so nothing jumps.
 * Row convention: the name cell is the link that opens a row; other actions live in the row's menu.
 */
export function DataTable<T>({
  id,
  list,
  columns,
  rowKey,
  caption,
  searchLabel,
  filters = [],
  rowActions,
  selection,
  toolbarStart,
  toolbarEnd,
  selectionBar,
  empty,
  noSearch,
  rowClassName,
  grid,
  sortOptions,
}: DataTableProps<T>) {
  const { t, formatNumber } = useLocale()
  const searchId = useId()
  const [density, setDensity] = useStored<Density>(`dsp.table.${id}.density`, 'comfortable')
  const [hidden, setHidden] = useStored<string[]>(`dsp.table.${id}.hidden`, [])
  const { data, loading, error, query, setQuery, search, setSearch, reload } = list
  const visible = columns.filter((c) => !hidden.includes(c.id))
  const rows = data?.items ?? []
  const firstLoad = !data && loading
  const filtered = activeFilterCount(query) > 0 || query.q.trim() !== ''
  const compact = density === 'compact'

  const selectableKeys = useMemo(() => (selection ? rows.map(rowKey).filter((k) => selection.isSelectable?.(k) ?? true) : []), [rows, rowKey, selection])
  const allSelected = selection && selectableKeys.length > 0 && selectableKeys.every((k) => selection.selected.has(k))
  const someSelected = selection && selectableKeys.some((k) => selection.selected.has(k))
  const colCount = visible.length + (selection ? 1 : 0) + (rowActions ? 1 : 0)
  const emptyState = filtered ? (
    <EmptyState
      className="rounded-none border-0"
      icon={FunnelSimpleIcon}
      title={t('dataTable.noMatchTitle')}
      description={t('dataTable.noMatchBody')}
      action={
        <Button variant="outline" size="sm" onClick={() => (setSearch(''), setQuery({ q: '', filters: {}, ranges: {} }))}>
          {t('dataTable.clearAll')}
        </Button>
      }
    />
  ) : (
    <EmptyState className="rounded-none border-0" icon={empty.icon} title={empty.title} description={empty.description} action={empty.action} />
  )

  return (
    <div className="flex flex-col gap-3">
      <div className="flex flex-wrap items-center gap-2">
        {toolbarStart}
        {!noSearch && (
          <div className="relative w-full sm:w-72">
            <label htmlFor={searchId} className="sr-only">
              {searchLabel ?? t('dataTable.search')}
            </label>
            <MagnifyingGlassIcon className="pointer-events-none absolute start-2.5 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" aria-hidden="true" />
            <Input
              id={searchId}
              type="search"
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              placeholder={searchLabel ?? t('dataTable.search')}
              className="h-8 ps-8"
            />
          </div>
        )}
        {filters.map((f) => (
          <FilterControl key={f.field} def={f} query={query} facets={data?.facets?.[f.field]} onChange={setQuery} />
        ))}
        <div className="ms-auto flex items-center gap-1">
          {toolbarEnd}
          {grid ? (
            sortOptions?.length ? <SortSelect options={sortOptions} value={query.sort[0] ?? sortOptions[0].value} onChange={(v) => setQuery({ sort: [v] })} /> : null
          ) : (
            <ViewMenu columns={columns} hidden={hidden} onHiddenChange={setHidden} density={density} onDensityChange={setDensity} />
          )}
        </div>
      </div>

      <ActiveFilters filters={filters} query={query} onChange={setQuery} />

      {selectionBar}

      <ProblemAlert
        error={error}
        className="my-0"
        actions={
          <Button size="sm" variant="outline" onClick={reload}>
            <ArrowClockwiseIcon aria-hidden="true" />
            {t('dataTable.retry')}
          </Button>
        }
      />

      {grid ? (
        <section className="relative" aria-label={caption} aria-busy={loading || undefined}>
          {firstLoad ? (
            <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4" aria-hidden="true">
              {Array.from({ length: Math.min(query.pageSize, 8) }, (_, i) => (
                <div key={i} className="overflow-hidden rounded-xl border bg-card">
                  <Skeleton className="aspect-video w-full rounded-none" />
                  <div className="space-y-2 p-3">
                    <Skeleton className="h-4 w-32" />
                    <Skeleton className="h-3 w-20" />
                  </div>
                </div>
              ))}
            </div>
          ) : rows.length === 0 ? (
            !error && <div className="rounded-xl border bg-card">{emptyState}</div>
          ) : (
            <div className={cn(loading && data && 'opacity-60 transition-opacity')}>{grid(rows)}</div>
          )}
        </section>
      ) : (
      <div className="relative overflow-hidden rounded-xl border bg-card shadow-xs" aria-busy={loading || undefined}>
        {loading && data && <div className="absolute inset-x-0 top-0 z-10 h-0.5 overflow-hidden bg-primary/15" aria-hidden="true"><div className="h-full w-full bg-primary/70 motion-safe:animate-pulse" /></div>}
        <Table className={cn(compact && '[&_td]:py-1.5 [&_th]:h-9')}>
          <TableCaption className="sr-only">{caption}</TableCaption>
          <TableHeader className="sticky top-0 z-10 bg-card">
            <TableRow>
              {selection && (
                <TableHead className="w-10">
                  <Checkbox
                    checked={allSelected ? true : someSelected ? 'indeterminate' : false}
                    disabled={selectableKeys.length === 0}
                    onCheckedChange={(v) => {
                      const next = new Set(selection.selected)
                      for (const k of selectableKeys) (v === true ? next.add(k) : next.delete(k))
                      selection.onChange(next)
                    }}
                    aria-label={t('dataTable.selectPage')}
                  />
                </TableHead>
              )}
              {visible.map((c) => (
                <SortableHead key={c.id} column={c} query={query} onSort={(sort) => setQuery({ sort })} />
              ))}
              {rowActions && (
                <TableHead className="w-12">
                  <span className="sr-only">{t('dataTable.actions')}</span>
                </TableHead>
              )}
            </TableRow>
          </TableHeader>
          <TableBody className={cn(loading && data && 'opacity-60 transition-opacity')}>
            {firstLoad &&
              Array.from({ length: Math.min(query.pageSize, 8) }, (_, r) => (
                <TableRow key={r} aria-hidden="true">
                  {Array.from({ length: colCount }, (_, c) => (
                    <TableCell key={c}>
                      <Skeleton className={cn('h-4', c === (selection ? 1 : 0) ? 'w-40' : 'w-20')} />
                    </TableCell>
                  ))}
                </TableRow>
              ))}
            {!firstLoad && rows.length === 0 && !error && (
              <TableRow>
                <TableCell colSpan={colCount} className="p-0">
                  {emptyState}
                </TableCell>
              </TableRow>
            )}
            {rows.map((row) => {
              const key = rowKey(row)
              const actions = rowActions?.(row) ?? []
              const selectable = selection && (selection.isSelectable?.(key) ?? true)
              return (
                <TableRow key={key} data-state={selection?.selected.has(key) ? 'selected' : undefined} className={rowClassName?.(row)}>
                  {selection && (
                    <TableCell className="w-10">
                      {selectable && (
                        <Checkbox
                          checked={selection.selected.has(key)}
                          onCheckedChange={(v) => {
                            const next = new Set(selection.selected)
                            if (v === true) next.add(key)
                            else next.delete(key)
                            selection.onChange(next)
                          }}
                          aria-label={t('dataTable.selectRow')}
                        />
                      )}
                    </TableCell>
                  )}
                  {visible.map((c) => (
                    <TableCell key={c.id} className={cn(c.hideBelow && showFrom[c.hideBelow], c.numeric && 'text-end tabular-nums', c.className)}>
                      {c.cell(row)}
                    </TableCell>
                  ))}
                  {rowActions && (
                    <TableCell className="w-12 text-end">
                      {actions.length > 0 && <RowMenu actions={actions} />}
                    </TableCell>
                  )}
                </TableRow>
              )
            })}
          </TableBody>
        </Table>
      </div>
      )}

      {data && (
        <DataPagination
          page={query.page}
          pageSize={query.pageSize}
          totalCount={data.totalCount}
          onPageChange={(page) => setQuery({ page })}
          pageSizeOptions={[...PAGE_SIZES]}
          onPageSizeChange={(pageSize) => setQuery({ pageSize })}
        />
      )}
      {data && data.totalCount > 0 && (
        <p className="sr-only" aria-live="polite">
          {t('dataTable.resultCount', { count: data.totalCount, n: formatNumber(data.totalCount) })}
        </p>
      )}
    </div>
  )
}

/* ------------------------------------------------------------------ header cell */

function SortableHead<T>({ column, query, onSort }: { column: DataColumn<T>; query: ListQuery; onSort: (sort: string[]) => void }) {
  const { t } = useLocale()
  const field = column.sortable === true ? column.id : column.sortable || undefined
  const dir = field ? sortDirection(query.sort, field) : undefined
  const SortIcon = dir === 'ascending' ? CaretUpIcon : dir === 'descending' ? CaretDownIcon : CaretUpDownIcon
  return (
    <TableHead aria-sort={dir ?? (field ? 'none' : undefined)} className={cn(column.hideBelow && showFrom[column.hideBelow], column.numeric && 'text-end', column.headerClassName)}>
      {field ? (
        <Button
          variant="ghost"
          size="sm"
          className={cn('-ms-2 h-8 gap-1 px-2 font-medium', column.numeric && '-me-2 ms-0', dir ? 'text-foreground' : 'text-muted-foreground')}
          onClick={(e) => onSort(toggleSort(query.sort, field, e.shiftKey))}
          title={t('dataTable.sortHint')}
        >
          {column.header}
          <SortIcon className={cn('size-3.5', !dir && 'opacity-60')} aria-hidden="true" />
        </Button>
      ) : (
        column.header
      )}
    </TableHead>
  )
}

/* ------------------------------------------------------------------ row actions */

function RowMenu({ actions }: { actions: RowAction[] }) {
  const { t, dir } = useLocale()
  return (
    <DropdownMenu dir={dir}>
      <DropdownMenuTrigger asChild>
        <Button variant="ghost" size="icon-sm" aria-label={t('dataTable.rowActions')}>
          <DotsThreeIcon weight="bold" aria-hidden="true" />
        </Button>
      </DropdownMenuTrigger>
      <DropdownMenuContent align="end" className="min-w-44">
        {actions.map((a, i) => {
          const IconCmp = a.icon
          const content = (
            <>
              {IconCmp && <IconCmp aria-hidden="true" />}
              {a.label}
            </>
          )
          return (
            <div key={i} className="contents">
              {a.separatorBefore && i > 0 && <DropdownMenuSeparator />}
              {a.href ? (
                <DropdownMenuItem asChild disabled={a.disabled} variant={a.destructive ? 'destructive' : 'default'}>
                  <Link to={a.href}>{content}</Link>
                </DropdownMenuItem>
              ) : (
                <DropdownMenuItem disabled={a.disabled} variant={a.destructive ? 'destructive' : 'default'} onSelect={a.onSelect}>
                  {content}
                </DropdownMenuItem>
              )}
            </div>
          )
        })}
      </DropdownMenuContent>
    </DropdownMenu>
  )
}

/* ------------------------------------------------------------------ view menu (columns, density) */

function ViewMenu<T>({
  columns,
  hidden,
  onHiddenChange,
  density,
  onDensityChange,
}: {
  columns: DataColumn<T>[]
  hidden: string[]
  onHiddenChange: (v: string[]) => void
  density: Density
  onDensityChange: (d: Density) => void
}) {
  const { t, dir } = useLocale()
  const hideable = columns.filter((c, i) => c.hideable ?? i > 0)
  return (
    <DropdownMenu dir={dir}>
      <DropdownMenuTrigger asChild>
        <Button variant="ghost" size="sm" className="h-8">
          <ColumnsIcon aria-hidden="true" />
          <span className="sr-only sm:not-sr-only">{t('dataTable.view')}</span>
        </Button>
      </DropdownMenuTrigger>
      <DropdownMenuContent align="end" className="min-w-52">
        <DropdownMenuLabel>{t('dataTable.density')}</DropdownMenuLabel>
        <DropdownMenuCheckboxItem checked={density === 'comfortable'} onCheckedChange={() => onDensityChange('comfortable')}>
          {t('dataTable.comfortable')}
        </DropdownMenuCheckboxItem>
        <DropdownMenuCheckboxItem checked={density === 'compact'} onCheckedChange={() => onDensityChange('compact')}>
          {t('dataTable.compact')}
        </DropdownMenuCheckboxItem>
        {hideable.length > 0 && (
          <>
            <DropdownMenuSeparator />
            <DropdownMenuLabel>{t('dataTable.columns')}</DropdownMenuLabel>
            {hideable.map((c) => (
              <DropdownMenuCheckboxItem
                key={c.id}
                checked={!hidden.includes(c.id)}
                onSelect={(e) => e.preventDefault()}
                onCheckedChange={(v) => onHiddenChange(v ? hidden.filter((h) => h !== c.id) : [...hidden, c.id])}
              >
                {c.label ?? (typeof c.header === 'string' ? c.header : c.id)}
              </DropdownMenuCheckboxItem>
            ))}
          </>
        )}
      </DropdownMenuContent>
    </DropdownMenu>
  )
}

/* ------------------------------------------------------------------ filters */

function optionsFor(def: FilterDef, facets: FacetValue[] | undefined, t: (k: string) => string): Array<FilterOption & { count?: number }> {
  if (def.kind === 'boolean') {
    const counts = new Map(facets?.map((f) => [f.value.toLowerCase(), f.count]))
    return [
      { value: 'true', label: t('dataTable.yes'), count: counts.get('true') },
      { value: 'false', label: t('dataTable.no'), count: counts.get('false') },
    ]
  }
  if (def.options) {
    const counts = new Map(facets?.map((f) => [f.value, f.count]))
    return def.options.map((o) => ({ ...o, count: counts.get(o.value) }))
  }
  return (facets ?? []).map((f) => ({ value: f.value, label: def.formatValue?.(f.value) ?? f.value, count: f.count }))
}

function FilterControl({ def, query, facets, onChange }: { def: FilterDef; query: ListQuery; facets?: FacetValue[]; onChange: ServerList<unknown>['setQuery'] }) {
  const { t, formatNumber, dir } = useLocale()
  const selected = query.filters[def.field] ?? []
  const set = (values: string[]) => onChange({ filters: { ...query.filters, [def.field]: values } })

  if (def.kind === 'text') return <TextFilter def={def} value={selected[0] ?? ''} onCommit={(v) => set(v ? [v] : [])} />
  if (def.kind === 'dateRange') return <DateRangeFilter def={def} query={query} onChange={onChange} />

  const options = optionsFor(def, facets, t)
  const single = def.kind !== 'multiSelect'
  const toggle = (value: string) =>
    single ? set(selected.includes(value) ? [] : [value]) : set(selected.includes(value) ? selected.filter((v) => v !== value) : [...selected, value])
  const labelOf = (v: string) => options.find((o) => o.value === v)?.label ?? def.formatValue?.(v) ?? v

  return (
    <Popover>
      <PopoverTrigger asChild>
        <Button variant="outline" size="sm" className={cn('h-8 border-dashed', selected.length > 0 && 'border-solid')}>
          <FunnelSimpleIcon aria-hidden="true" />
          {def.label}
          {selected.length > 0 && (
            <>
              <span className="mx-0.5 h-4 w-px bg-border" aria-hidden="true" />
              {selected.length > 2 ? (
                <Badge variant="secondary" className="rounded-sm px-1 font-normal">
                  {t('dataTable.nSelected', { n: formatNumber(selected.length) })}
                </Badge>
              ) : (
                selected.map((v) => (
                  <Badge key={v} variant="secondary" className="max-w-32 truncate rounded-sm px-1 font-normal">
                    {labelOf(v)}
                  </Badge>
                ))
              )}
            </>
          )}
        </Button>
      </PopoverTrigger>
      <PopoverContent className="w-64 p-0" align="start" dir={dir}>
        <Command>
          {options.length > 7 && <CommandInput placeholder={def.label} />}
          <CommandList>
            <CommandEmpty>{t('dataTable.noOptions')}</CommandEmpty>
            <CommandGroup>
              {options.map((o) => {
                const on = selected.includes(o.value)
                const OptionIcon = o.icon
                return (
                  <CommandItem key={o.value} value={`${o.label} ${o.value}`} onSelect={() => toggle(o.value)} aria-selected={on}>
                    <span
                      className={cn(
                        'flex size-4 shrink-0 items-center justify-center border border-primary',
                        single ? 'rounded-full' : 'rounded-sm',
                        on ? 'bg-primary text-primary-foreground' : 'opacity-60 [&_svg]:invisible',
                      )}
                      aria-hidden="true"
                    >
                      <CheckIcon className="size-3" weight="bold" />
                    </span>
                    {OptionIcon && <OptionIcon className="text-muted-foreground" aria-hidden="true" />}
                    <span className="min-w-0 flex-1 truncate">{o.label}</span>
                    {o.count !== undefined && <span className="ms-auto font-mono text-xs text-muted-foreground tabular-nums">{formatNumber(o.count)}</span>}
                  </CommandItem>
                )
              })}
            </CommandGroup>
            {selected.length > 0 && (
              <>
                <CommandSeparator />
                <CommandGroup>
                  <CommandItem onSelect={() => set([])} className="justify-center text-center">
                    {t('dataTable.clearFilter')}
                  </CommandItem>
                </CommandGroup>
              </>
            )}
          </CommandList>
        </Command>
      </PopoverContent>
    </Popover>
  )
}

function TextFilter({ def, value, onCommit }: { def: FilterDef; value: string; onCommit: (v: string) => void }) {
  const id = useId()
  const [text, setText] = useState(value)
  useEffect(() => setText(value), [value])
  useEffect(() => {
    if (text.trim() === value) return
    const timer = setTimeout(() => onCommit(text.trim()), 300)
    return () => clearTimeout(timer)
  }, [text, value, onCommit])
  return (
    <div className="w-40">
      <label htmlFor={id} className="sr-only">
        {def.label}
      </label>
      <Input id={id} value={text} onChange={(e) => setText(e.target.value)} placeholder={def.label} className="h-8" />
    </div>
  )
}

function DateRangeFilter({ def, query, onChange }: { def: FilterDef; query: ListQuery; onChange: ServerList<unknown>['setQuery'] }) {
  const { t, formatDate, dir } = useLocale()
  const range = query.ranges[def.field] ?? {}
  const fromId = useId()
  const toId = useId()
  const set = (patch: { from?: string; to?: string }) => onChange({ ranges: { ...query.ranges, [def.field]: { ...range, ...patch } } })
  const summary =
    range.from && range.to
      ? `${formatDate(range.from)} – ${formatDate(range.to)}`
      : range.from
        ? t('dataTable.fromDate', { date: formatDate(range.from) })
        : range.to
          ? t('dataTable.toDate', { date: formatDate(range.to) })
          : undefined
  return (
    <Popover>
      <PopoverTrigger asChild>
        <Button variant="outline" size="sm" className={cn('h-8 border-dashed', summary && 'border-solid')}>
          <FunnelSimpleIcon aria-hidden="true" />
          {def.label}
          {summary && (
            <Badge variant="secondary" className="rounded-sm px-1 font-normal">
              {summary}
            </Badge>
          )}
        </Button>
      </PopoverTrigger>
      <PopoverContent className="w-64 space-y-3" align="start" dir={dir}>
        <div className="space-y-1.5">
          <label htmlFor={fromId} className="text-sm font-medium">
            {t('dataTable.from')}
          </label>
          <Input id={fromId} type="date" value={range.from ?? ''} max={range.to} onChange={(e) => set({ from: e.target.value || undefined })} className="h-8" />
        </div>
        <div className="space-y-1.5">
          <label htmlFor={toId} className="text-sm font-medium">
            {t('dataTable.to')}
          </label>
          <Input id={toId} type="date" value={range.to ?? ''} min={range.from} onChange={(e) => set({ to: e.target.value || undefined })} className="h-8" />
        </div>
        {summary && (
          <Button variant="ghost" size="sm" className="w-full" onClick={() => set({ from: undefined, to: undefined })}>
            {t('dataTable.clearFilter')}
          </Button>
        )}
      </PopoverContent>
    </Popover>
  )
}

/* ------------------------------------------------------------------ active filter chips */

function ActiveFilters({ filters, query, onChange }: { filters: FilterDef[]; query: ListQuery; onChange: ServerList<unknown>['setQuery'] }) {
  const { t, formatDate } = useLocale()
  const chips: Array<{ key: string; label: string; remove: () => void }> = []
  for (const def of filters) {
    for (const v of query.filters[def.field] ?? []) {
      const option = def.options?.find((o) => o.value === v)
      const valueLabel = def.kind === 'boolean' ? (v === 'true' ? t('dataTable.yes') : t('dataTable.no')) : (option?.label ?? def.formatValue?.(v) ?? v)
      chips.push({
        key: `${def.field}=${v}`,
        label: `${def.label}: ${valueLabel}`,
        remove: () => onChange({ filters: { ...query.filters, [def.field]: (query.filters[def.field] ?? []).filter((x) => x !== v) } }),
      })
    }
    const r = query.ranges[def.field]
    if (r && (r.from || r.to)) {
      chips.push({
        key: `${def.field}:range`,
        label: `${def.label}: ${r.from ? formatDate(r.from) : '…'} – ${r.to ? formatDate(r.to) : '…'}`,
        remove: () => {
          const ranges = { ...query.ranges }
          delete ranges[def.field]
          onChange({ ranges })
        },
      })
    }
  }
  if (chips.length === 0) return null
  return (
    <div className="flex flex-wrap items-center gap-1.5" aria-label={t('dataTable.activeFilters')} role="group">
      {chips.map((c) => (
        <Badge key={c.key} variant="secondary" className="gap-1 pe-0.5 font-normal">
          {c.label}
          <Button variant="ghost" size="icon-sm" className="size-5 rounded-full" onClick={c.remove} aria-label={t('dataTable.removeFilter', { filter: c.label })}>
            <XIcon className="size-3" aria-hidden="true" />
          </Button>
        </Badge>
      ))}
      {chips.length > 1 && (
        <Button variant="link" size="sm" className="h-6 px-1" onClick={() => onChange({ filters: {}, ranges: {} })}>
          {t('dataTable.clearAll')}
        </Button>
      )}
    </div>
  )
}

/** Cell helper: the row's name as the link that opens it, with a secondary line (code, description…). */
export function NameCell({ to, name, secondary, lang }: { to?: string; name: ReactNode; secondary?: ReactNode; lang?: string }) {
  return (
    <div className="min-w-0 max-w-sm">
      {to ? (
        <Link to={to} className="font-medium text-foreground underline-offset-4 hover:underline focus-visible:underline" lang={lang}>
          {name}
        </Link>
      ) : (
        <span className="font-medium" lang={lang}>
          {name}
        </span>
      )}
      {secondary && <div className="truncate text-xs text-muted-foreground">{secondary}</div>}
    </div>
  )
}
