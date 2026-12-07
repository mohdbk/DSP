import { queueAdminApi, useLocale, type QueueOverview } from '@/shared'
import { useCallback, useEffect, useMemo, useState } from 'react'

// One request per page load, shared by every row and chip (and refreshed after the Queues page saves a name).
let cache: Promise<QueueOverview[]> | undefined
const listeners = new Set<() => void>()

function load(): Promise<QueueOverview[]> {
  cache ??= queueAdminApi.list().catch(() => {
    cache = undefined // a failed load is retried next time; codes show meanwhile
    return []
  })
  return cache
}

/** Drops the cached names (after a save) and tells every user of the hook to reload. */
export function invalidateQueueNames() {
  cache = undefined
  for (const notify of listeners) notify()
}

/**
 * Queue display names (stored with the queue settings, edited on the Queues page). Codes appear only where no name
 * has been set yet. Shared by the inbox, task chips and the Studio's queue pickers.
 */
export function useQueueNames() {
  const { l } = useLocale()
  const [queues, setQueues] = useState<QueueOverview[]>([])
  const [version, setVersion] = useState(0)
  useEffect(() => {
    const notify = () => setVersion((v) => v + 1)
    listeners.add(notify)
    return () => void listeners.delete(notify)
  }, [])
  useEffect(() => {
    let live = true
    void load().then((q) => live && setQueues(q))
    return () => {
      live = false
    }
  }, [version])
  const byCode = useMemo(() => new Map(queues.map((q) => [q.queue, q])), [queues])
  const label = useCallback(
    (code: string | null | undefined) => {
      if (!code) return ''
      const q = byCode.get(code)
      return (q?.name && l(q.name)) || code
    },
    [byCode, l],
  )
  return { queues, label }
}
