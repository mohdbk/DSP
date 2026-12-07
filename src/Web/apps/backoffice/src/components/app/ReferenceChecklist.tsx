import { WarningIcon } from '@phosphor-icons/react'
import { referenceApi, useAsync, useLocale } from '@/shared'
import { CheckboxInput } from '@/components/fields'
import { Skeleton } from '@/components/ui/skeleton'

/**
 * Pick several items of a reference list (Administration → Reference data) as checkboxes; the value is their codes.
 * Codes that are no longer active in the list stay shown, ticked and marked, so an editor can see and untick them
 * (the server refuses them on save).
 */
export function ReferenceChecklist({ id, list, legend, hint, value, onChange, error, columns = 3 }: {
  id: string
  list: string
  legend: string
  hint?: string
  value: string[] | undefined
  onChange: (codes: string[]) => void
  error?: string
  columns?: 2 | 3
}) {
  const { t, l } = useLocale()
  const items = useAsync((signal) => referenceApi.list(list, signal), `ref-list:${list}`)
  const selected = value ?? []
  const known = new Set(items.data?.items.map((i) => i.code))
  const stale = items.data ? selected.filter((c) => !known.has(c)) : []
  const toggle = (code: string, on: boolean) => onChange(on ? [...selected.filter((c) => c !== code), code] : selected.filter((c) => c !== code))

  return (
    <fieldset className="flex flex-col gap-2" aria-describedby={hint ? `${id}-hint` : undefined}>
      <legend className="mb-1 text-sm font-medium">{legend}</legend>
      {hint && (
        <p id={`${id}-hint`} className="-mt-1 text-xs text-muted-foreground">
          {hint}
        </p>
      )}
      {items.loading && !items.data ? (
        <Skeleton className="h-16 w-full" />
      ) : items.error ? (
        <p className="text-sm text-destructive">{t('referenceChecklist.loadError')}</p>
      ) : (
        <div className={columns === 3 ? 'grid gap-x-6 gap-y-2.5 sm:grid-cols-2 xl:grid-cols-3' : 'grid gap-x-6 gap-y-2.5 sm:grid-cols-2'}>
          {items.data?.items.map((item) => (
            <CheckboxInput key={item.code} id={`${id}-${item.code}`} label={l(item.labels) || item.code} checked={selected.includes(item.code)} onChange={(on) => toggle(item.code, on)} />
          ))}
          {stale.map((code) => (
            <div key={code} className="flex items-center gap-2">
              <CheckboxInput id={`${id}-${code}`} label={code} checked onChange={(on) => toggle(code, on)} />
              <WarningIcon className="size-4 shrink-0 text-warning" aria-hidden="true" />
              <span className="text-xs text-muted-foreground">{t('referenceChecklist.inactive')}</span>
            </div>
          ))}
        </div>
      )}
      {error && <p className="text-sm text-destructive">{error}</p>}
    </fieldset>
  )
}
