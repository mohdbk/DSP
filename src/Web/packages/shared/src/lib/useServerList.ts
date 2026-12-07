// ---- server-side lists: the hook (UI-free; the back office DataTable and the portal both use it) ----
import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { useSearchParams } from 'react-router'
import { applyListPatch, fromSearchParams, toSearchParams, type ListQuery, type ListQueryPatch, type ListResult } from './listQuery'

export interface ServerListOptions {
  defaults?: Partial<ListQuery>
  /** Prefix for this list's URL parameters when a page has more than one list. */
  prefix?: string
  /** Extra inputs that change the request without being part of the URL query (e.g. a tab); a change reloads. */
  key?: string
  /** Debounce for the search text (ms). */
  debounceMs?: number
  /** Keep the query in component state instead of the URL (pickers, dialogs). Default true. */
  inUrl?: boolean
  /** When false nothing is fetched (e.g. a picker that is closed). Default true. */
  enabled?: boolean
}

export interface ServerList<T> {
  /** The last loaded page; kept while the next one loads, so the layout never jumps. */
  data: ListResult<T> | undefined
  /** True while a request is in flight (first load or refresh). */
  loading: boolean
  error: unknown
  /** The committed query (what the data reflects or is loading). */
  query: ListQuery
  setQuery: (patch: ListQueryPatch) => void
  /** The search box text: updates at once, commits to the query after the debounce. */
  search: string
  setSearch: (text: string) => void
  reload: () => void
}

/**
 * State in the URL (?q=&sort=&page=&pageSize=&f.x=), debounced text search, page reset on any change to the result set,
 * previous data kept while loading, stale requests aborted.
 */
export function useServerList<T>(
  fetcher: (query: ListQuery, signal: AbortSignal) => Promise<ListResult<T>>,
  { defaults, prefix = '', key = '', debounceMs = 300, inUrl = true, enabled = true }: ServerListOptions = {},
): ServerList<T> {
  const [urlParams, setUrlParams] = useSearchParams()
  const [localParams, setLocalParams] = useState(() => new URLSearchParams())
  const params = inUrl ? urlParams : localParams
  const setParams = useCallback(
    (update: (current: URLSearchParams) => URLSearchParams, options?: { replace?: boolean }) => {
      if (inUrl) setUrlParams(update, options)
      else setLocalParams(update)
    },
    [inUrl, setUrlParams],
  )
  const defaultsKey = JSON.stringify(defaults ?? {})
  // eslint-disable-next-line react-hooks/exhaustive-deps
  const stableDefaults = useMemo(() => defaults, [defaultsKey])
  const query = useMemo(() => fromSearchParams(params, stableDefaults, prefix), [params, stableDefaults, prefix])
  const queryRef = useRef(query)
  queryRef.current = query

  const setQuery = useCallback(
    (patch: ListQueryPatch) => {
      setParams((current) => toSearchParams(applyListPatch(fromSearchParams(current, stableDefaults, prefix), patch), current, stableDefaults, prefix), { replace: true })
    },
    [setParams, stableDefaults, prefix],
  )

  // Search text: local at once, committed after the debounce (and only when it changed).
  const [search, setSearchState] = useState(query.q)
  const typing = useRef(false)
  useEffect(() => {
    if (!typing.current) setSearchState(query.q) // back/forward or a chip changed the URL
  }, [query.q])
  useEffect(() => {
    if (!typing.current) return
    const timer = setTimeout(() => {
      typing.current = false
      if (search.trim() !== queryRef.current.q.trim()) setQuery({ q: search })
    }, debounceMs)
    return () => clearTimeout(timer)
  }, [search, debounceMs, setQuery])
  const setSearch = useCallback((text: string) => {
    typing.current = true
    setSearchState(text)
  }, [])

  // Loading: abort the stale request, keep the previous page until the new one arrives.
  // The language is part of the request (localized names sort in it): switching reloads.
  const { i18n } = useTranslation()
  const requestKey = `${key}|${i18n.language}|${JSON.stringify(query)}`
  const [nonce, setNonce] = useState(0)
  const [state, setState] = useState<{ data?: ListResult<T>; error?: unknown; settledFor?: string }>({})
  const fetcherRef = useRef(fetcher)
  fetcherRef.current = fetcher
  useEffect(() => {
    if (!enabled) return
    const controller = new AbortController()
    const settledFor = `${requestKey}#${nonce}`
    fetcherRef.current(queryRef.current, controller.signal).then(
      (data) => {
        if (controller.signal.aborted) return
        // The server may clamp the page (e.g. after deleting the last row of the last page): follow it.
        setState({ data, settledFor })
        if (data.page !== queryRef.current.page && data.totalCount > 0 && data.items.length > 0) setQuery({ page: data.page })
      },
      (error: unknown) => {
        if (!controller.signal.aborted) setState((prev) => ({ data: prev.data, error, settledFor }))
      },
    )
    return () => controller.abort()
  }, [requestKey, nonce, setQuery, enabled])

  const reload = useCallback(() => setNonce((n) => n + 1), [])
  return {
    data: state.data,
    loading: enabled && state.settledFor !== `${requestKey}#${nonce}`,
    error: state.settledFor === `${requestKey}#${nonce}` ? state.error : undefined,
    query,
    setQuery,
    search,
    setSearch,
    reload,
  }
}
