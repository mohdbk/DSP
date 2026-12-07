import { useEffect, useRef, useState } from 'react'

/** True when the OS or the accessibility panel (html[data-motion=reduce]) asks for reduced motion. */
export function prefersReducedMotion(): boolean {
  if (typeof window === 'undefined') return true
  return document.documentElement.dataset.motion === 'reduce' || window.matchMedia('(prefers-reduced-motion: reduce)').matches
}

/**
 * Entrance once for a list the citizen filters, searches or pages through. Returns a class for the list
 * container: empty until the first results have had time to enter, then `motion-settled`, which makes later
 * results (new cards after a search, a filter or the next page) appear at once. `ready` is false while the first
 * results are still loading (placeholders don't count).
 */
export function useEnterOnce(ready = true): string {
  const [settled, setSettled] = useState(false)
  useEffect(() => {
    if (!ready || settled) return
    // Longest entrance: 250 ms stagger cap + 300 ms card entrance.
    const timer = window.setTimeout(() => setSettled(true), 600)
    return () => window.clearTimeout(timer)
  }, [ready, settled])
  return settled ? 'motion-settled' : ''
}

/** Smooth count-up to `value` (ease-out, ~700 ms); jumps straight to the value under reduced motion. */
export function useCountUp(value: number, durationMs = 700): number {
  const [shown, setShown] = useState(() => (prefersReducedMotion() ? value : 0))
  const from = useRef(0)
  useEffect(() => {
    if (prefersReducedMotion()) {
      from.current = value
      const id = requestAnimationFrame(() => setShown(value))
      return () => cancelAnimationFrame(id)
    }
    const start = performance.now()
    const begin = from.current
    let frame = 0
    const tick = (now: number) => {
      const p = Math.min(1, (now - start) / durationMs)
      const eased = 1 - Math.pow(1 - p, 3)
      setShown(Math.round(begin + (value - begin) * eased))
      if (p < 1) frame = requestAnimationFrame(tick)
      else from.current = value
    }
    frame = requestAnimationFrame(tick)
    return () => cancelAnimationFrame(frame)
  }, [value, durationMs])
  return shown
}

/** Live reduced-motion preference (OS setting or the accessibility panel's html[data-motion=reduce]). */
export function useReducedMotion(): boolean {
  const [reduced, setReduced] = useState(prefersReducedMotion)
  useEffect(() => {
    const update = () => setReduced(prefersReducedMotion())
    const query = window.matchMedia('(prefers-reduced-motion: reduce)')
    query.addEventListener('change', update)
    const mo = new MutationObserver(update)
    mo.observe(document.documentElement, { attributes: true, attributeFilter: ['data-motion'] })
    return () => {
      query.removeEventListener('change', update)
      mo.disconnect()
    }
  }, [])
  return reduced
}
