import { useEffect, useMemo } from 'react'

/**
 * Auto placeholders for loading states (pair with `AutoSkeleton` from @dsp/ui).
 *
 * Returns placeholder items with the shape of the *last response seen* for `key`: same number of items and the same
 * text lengths, so the skeleton matches what is about to appear and nothing shifts when the data arrives. On a first
 * visit it returns `fallback()` (generated placeholders of typical length).
 *
 * The remembered copy is the real response (text is never shown: AutoSkeleton makes it transparent, it only shapes the
 * line boxes; masked text wraps differently and would shift the layout). So `remember` is for public data only
 * (catalogue); never use it for a signed-in user's data, which gets generated placeholders instead.
 */
export function usePlaceholders<T>(key: string, data: readonly T[] | undefined, fallback: () => T[], { remember = false, max = 24 }: { remember?: boolean; max?: number } = {}): T[] {
  const storageKey = `dsp.placeholder.${key}`

  useEffect(() => {
    if (!remember || !data) return
    try {
      window.localStorage.setItem(storageKey, JSON.stringify(data.slice(0, max)))
    } catch {
      // storage full or unavailable: placeholders fall back to generated ones
    }
  }, [remember, data, storageKey, max])

  // Read once per key: the placeholder must not change while it is on screen.
  // eslint-disable-next-line react-hooks/exhaustive-deps
  return useMemo(() => (remember && read<T>(storageKey)) || fallback(), [storageKey, remember])
}

function read<T>(storageKey: string): T[] | undefined {
  try {
    const raw = window.localStorage.getItem(storageKey)
    const parsed = raw ? (JSON.parse(raw) as T[]) : undefined
    return Array.isArray(parsed) && parsed.length > 0 ? parsed : undefined
  } catch {
    return undefined
  }
}

