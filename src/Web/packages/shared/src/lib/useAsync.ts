import { useCallback, useEffect, useState } from 'react'

export interface AsyncState<T> {
  data: T | undefined
  error: unknown
  loading: boolean
  reload: () => void
}

interface Settled<T> {
  requestId: string
  key: string
  data?: T
  error?: unknown
}

/**
 * Runs an abortable loader whenever `key` changes or reload() is called.
 * Previous data for the same key stays available while reloading.
 */
export function useAsync<T>(loader: (signal: AbortSignal) => Promise<T>, key: string): AsyncState<T> {
  const [nonce, setNonce] = useState(0)
  const [settled, setSettled] = useState<Settled<T>>()
  const requestId = `${key}#${nonce}`

  useEffect(() => {
    const controller = new AbortController()
    loader(controller.signal).then(
      (data) => {
        if (!controller.signal.aborted) setSettled({ requestId, key, data })
      },
      (error: unknown) => {
        if (!controller.signal.aborted) setSettled((prev) => ({ requestId, key, data: prev?.key === key ? prev.data : undefined, error }))
      },
    )
    return () => controller.abort()
    // the loader closure changes every render; requestId identifies the request
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [requestId])

  const reload = useCallback(() => setNonce((n) => n + 1), [])
  const current = settled?.requestId === requestId
  return {
    data: settled?.key === key ? settled.data : undefined,
    error: current ? settled?.error : undefined,
    loading: !current,
    reload,
  }
}
