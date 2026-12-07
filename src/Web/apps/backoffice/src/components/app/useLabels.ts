import { listQuery, type ListQuery, type ListResult } from '@/shared'
import { useCallback, useEffect, useState } from 'react'

/**
 * Names for codes shown in a table or as filter facets (entity types, record types, services…): asks the list
 * endpoint for exactly those codes (f.<valueField>=…), never the whole list. Unknown codes show as themselves.
 */
export function useLabels<T>(
  fetcher: (query: ListQuery, signal: AbortSignal) => Promise<ListResult<T>>,
  codes: readonly string[],
  valueOf: (row: T) => string,
  labelOf: (row: T) => string,
  valueField = 'code',
): (code: string) => string {
  const [names, setNames] = useState<Record<string, string>>({})
  const wanted = [...new Set(codes.filter(Boolean))].sort()
  const missing = wanted.filter((c) => !(c in names))
  const key = missing.join('|')
  useEffect(() => {
    if (!key) return
    const controller = new AbortController()
    const ask = key.split('|')
    fetcher({ ...listQuery({ filters: { [valueField]: ask } }), pageSize: Math.min(100, ask.length) }, controller.signal).then(
      (r) =>
        setNames((prev) => {
          const next = { ...prev }
          for (const c of ask) next[c] = c // remember misses too, so they are not asked again
          for (const row of r.items) next[valueOf(row)] = labelOf(row) || valueOf(row)
          return next
        }),
      () => undefined,
    )
    return () => controller.abort()
    // fetcher/valueOf/labelOf are stable per page; the codes decide
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [key, valueField])
  return useCallback((code: string) => names[code] ?? code, [names])
}
