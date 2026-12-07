/** Undo / redo history for an editor's whole document (pure, unit-tested). */
export interface History<T> {
  past: T[]
  future: T[]
}

export const emptyHistory = <T,>(): History<T> => ({ past: [], future: [] })

/** Records the value being replaced by an edit; a new edit clears what could be redone. */
export function record<T>(h: History<T>, current: T, limit = 100): History<T> {
  return { past: [...h.past, current].slice(-limit), future: [] }
}

/** The previous value and the history after undoing, or null when there is nothing to undo. */
export function undo<T>(h: History<T>, current: T): { value: T; history: History<T> } | null {
  if (!h.past.length) return null
  return { value: h.past[h.past.length - 1], history: { past: h.past.slice(0, -1), future: [current, ...h.future] } }
}

export function redo<T>(h: History<T>, current: T): { value: T; history: History<T> } | null {
  if (!h.future.length) return null
  return { value: h.future[0], history: { past: [...h.past, current], future: h.future.slice(1) } }
}
