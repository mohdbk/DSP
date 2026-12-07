import { useEffect, useMemo, useState } from 'react'
import { listCodesIn, resolveListRefs, type ReferenceListData } from './referenceLists'

type Loader = (code: string, signal?: AbortSignal) => Promise<ReferenceListData>

// Set by the app's API layer (@dsp/shared), so this package needs no HTTP client of its own.
let loader: Loader = async (code) => {
  const res = await fetch(`/api/reference/lists/${encodeURIComponent(code)}`)
  if (!res.ok) throw new Error(`Reference list ${code}: HTTP ${res.status}`)
  return (await res.json()) as ReferenceListData
}

/** Where reference lists are loaded from (called once by @dsp/shared with its authenticated API client). */
export function configureReferenceLists(load: Loader) {
  loader = load
}

// One request per list per page session; lists change rarely (the server also caches for a minute).
const cache = new Map<string, Promise<ReferenceListData | undefined>>()

function load(code: string): Promise<ReferenceListData | undefined> {
  let pending = cache.get(code)
  if (!pending) {
    pending = loader(code).catch(() => {
      cache.delete(code) // retry next time
      return undefined
    })
    cache.set(code, pending)
  }
  return pending
}

/**
 * The schema with its reference-list fields resolved into labelled choices (see resolveListRefs).
 * `ready` is false while lists the schema needs are loading.
 */
export function useResolvedSchema<T>(schema: T, lang: string): { schema: T; ready: boolean } {
  const codes = useMemo(() => listCodesIn(schema), [schema])
  const key = codes.join('|')
  const [lists, setLists] = useState<Record<string, ReferenceListData | undefined>>({})
  const [loadedKey, setLoadedKey] = useState('')

  useEffect(() => {
    if (!codes.length) return
    let alive = true
    void Promise.all(codes.map(async (c) => [c, await load(c)] as const)).then((pairs) => {
      if (!alive) return
      setLists(Object.fromEntries(pairs))
      setLoadedKey(key)
    })
    return () => {
      alive = false
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps -- codes is derived from key
  }, [key])

  const resolved = useMemo(() => (codes.length ? resolveListRefs(schema, lists, lang) : schema), [schema, lists, lang, codes.length])
  return { schema: resolved, ready: codes.length === 0 || loadedKey === key }
}
