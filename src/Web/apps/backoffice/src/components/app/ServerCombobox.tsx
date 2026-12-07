import { listQuery, useLocale, useServerList, type ListQuery, type ListResult } from '@/shared'
import { CaretUpDownIcon, CheckIcon, XIcon } from '@phosphor-icons/react'
import { useEffect, useMemo, useState } from 'react'
import { FieldShell } from '@/components/fields'
import { Button } from '@/components/ui/button'
import { Command, CommandEmpty, CommandGroup, CommandInput, CommandItem, CommandList } from '@/components/ui/command'
import { Popover, PopoverContent, PopoverTrigger } from '@/components/ui/popover'
import { Spinner } from './Spinner'
import { cn } from '@/lib/utils'

export interface ServerComboboxProps<T> {
  id: string
  label: string
  hint?: string
  error?: string
  isRequired?: boolean
  isDisabled?: boolean
  value: string | null | undefined
  onChange: (value: string | null, row?: T) => void
  /** A list endpoint with the shared contract (q, sort, page, pageSize, f.<field>). */
  fetcher: (query: ListQuery, signal: AbortSignal) => Promise<ListResult<T>>
  valueOf: (row: T) => string
  labelOf: (row: T) => string
  /** Secondary line under each option (code, description…). */
  detailOf?: (row: T) => string | undefined
  /** Server field that holds the value, used to look up the label of the current value (default "code"). */
  valueField?: string
  /** Fixed filters, e.g. { isActive: ['true'] }. */
  filters?: Record<string, string[]>
  sort?: string[]
  placeholder?: string
  /** Offer "None" (clears the value). */
  allowClear?: boolean
  /** Shown for a value the list does not have (e.g. a name saved with it), instead of the raw value. */
  fallbackLabel?: string
  className?: string
}

/**
 * Picker for anything that can grow (services, processes, record types, layouts, connections, queues…): searches on
 * the server as you type (q, 20 per page), never loads the whole list. Built on useServerList (state kept locally).
 */
export function ServerCombobox<T>({
  id,
  label,
  hint,
  error,
  isRequired,
  isDisabled,
  value,
  onChange,
  fetcher,
  valueOf,
  labelOf,
  detailOf,
  valueField = 'code',
  filters,
  sort,
  placeholder,
  allowClear,
  fallbackLabel,
  className,
}: ServerComboboxProps<T>) {
  const { t, formatNumber, dir } = useLocale()
  const [open, setOpen] = useState(false)
  const filterKey = JSON.stringify(filters ?? {})
  const defaults = useMemo(() => ({ pageSize: 20, sort: sort ?? [], filters: JSON.parse(filterKey) as Record<string, string[]> }), [filterKey, sort])
  const list = useServerList<T>(fetcher, { inUrl: false, defaults, enabled: open })
  const items = list.data?.items ?? []

  // The label of the current value, which may not be on the first page of results.
  const [selected, setSelected] = useState<T>()
  const known = value ? items.find((r) => valueOf(r) === value) : undefined
  useEffect(() => {
    if (!value || known || (selected && valueOf(selected) === value)) return
    const controller = new AbortController()
    fetcher({ ...listQuery({ filters: { ...(JSON.parse(filterKey) as Record<string, string[]>), [valueField]: [value] } }), pageSize: 1 }, controller.signal).then(
      (r) => setSelected(r.items.find((x) => valueOf(x) === value) ?? r.items[0]),
      () => undefined,
    )
    return () => controller.abort()
    // fetcher and valueOf are stable in practice; the value and filters decide when to look up
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [value, filterKey, valueField, known])
  const current = known ?? (selected && value && valueOf(selected) === value ? selected : undefined)
  const shown = current ? labelOf(current) : value ? fallbackLabel || value : ''

  return (
    <FieldShell id={id} label={label} hint={hint} error={error} isRequired={isRequired} className={className}>
      <Popover open={open} onOpenChange={setOpen}>
        <PopoverTrigger asChild>
          <Button
            id={id}
            type="button"
            variant="outline"
            role="combobox"
            aria-expanded={open}
            aria-invalid={!!error || undefined}
            disabled={isDisabled}
            className={cn('w-full justify-between font-normal', !shown && 'text-muted-foreground')}
          >
            <span className="truncate">{shown || placeholder || t('combobox.choose')}</span>
            <CaretUpDownIcon className="ms-2 size-4 shrink-0 opacity-60" aria-hidden="true" />
          </Button>
        </PopoverTrigger>
        <PopoverContent className="w-(--radix-popover-trigger-width) min-w-72 p-0" align="start" dir={dir}>
          <Command shouldFilter={false}>
            <CommandInput value={list.search} onValueChange={list.setSearch} placeholder={t('combobox.search')} />
            <CommandList>
              {list.loading && !list.data ? (
                <div className="flex justify-center p-4">
                  <Spinner />
                </div>
              ) : (
                <CommandEmpty>{t('combobox.none')}</CommandEmpty>
              )}
              <CommandGroup>
                {allowClear && value && (
                  <CommandItem
                    value="__clear"
                    onSelect={() => {
                      onChange(null)
                      setOpen(false)
                    }}
                    className="text-muted-foreground"
                  >
                    <XIcon aria-hidden="true" />
                    {t('combobox.clear')}
                  </CommandItem>
                )}
                {items.map((row) => {
                  const v = valueOf(row)
                  const detail = detailOf?.(row)
                  return (
                    <CommandItem
                      key={v}
                      value={v}
                      onSelect={() => {
                        setSelected(row)
                        onChange(v, row)
                        setOpen(false)
                      }}
                    >
                      <CheckIcon className={cn('size-4', v === value ? 'opacity-100' : 'opacity-0')} aria-hidden="true" />
                      <span className="min-w-0 flex-1">
                        <span className="block truncate">{labelOf(row)}</span>
                        {detail && <span className="block truncate text-xs text-muted-foreground">{detail}</span>}
                      </span>
                    </CommandItem>
                  )
                })}
              </CommandGroup>
              {list.data && list.data.totalCount > items.length && (
                <p className="border-t px-3 py-2 text-xs text-muted-foreground">
                  {t('combobox.more', { shown: formatNumber(items.length), total: formatNumber(list.data.totalCount) })}
                </p>
              )}
            </CommandList>
          </Command>
        </PopoverContent>
      </Popover>
    </FieldShell>
  )
}

/** Several values from a growing list: chosen ones as removable chips, plus a server-searched picker to add more. */
export function ServerMultiCombobox<T>({
  id,
  label,
  hint,
  values,
  onChange,
  labelFor,
  ...picker
}: Omit<ServerComboboxProps<T>, 'value' | 'onChange' | 'allowClear'> & {
  values: string[]
  onChange: (values: string[]) => void
  /** Name for a chosen value (e.g. from useLabels). */
  labelFor: (value: string) => string
}) {
  const { t } = useLocale()
  return (
    <div className="flex flex-col gap-2">
      <ServerCombobox<T>
        id={id}
        label={label}
        hint={hint}
        value={null}
        onChange={(v) => v && !values.includes(v) && onChange([...values, v])}
        placeholder={t('combobox.add')}
        {...picker}
      />
      {values.length > 0 && (
        <ul className="flex flex-wrap gap-1.5" aria-label={label}>
          {values.map((v) => (
            <li key={v}>
              <span className="inline-flex items-center gap-1 rounded-md border bg-muted/50 py-0.5 ps-2 pe-0.5 text-sm">
                {labelFor(v)}
                <Button type="button" variant="ghost" size="icon-sm" className="size-6" aria-label={t('combobox.remove', { name: labelFor(v) })} onClick={() => onChange(values.filter((x) => x !== v))}>
                  <XIcon className="size-3" aria-hidden="true" />
                </Button>
              </span>
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}
