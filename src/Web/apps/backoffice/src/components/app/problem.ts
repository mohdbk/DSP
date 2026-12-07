import { ApiError } from '@/shared'

/** Text for an error, e.g. for toasts: the server's detail (already in the reader's language), else the fallback. */
export function problemText(error: unknown, fallback: string): string {
  if (error instanceof ApiError) return error.problem.detail || fallback
  if (error instanceof Error) return error.message || fallback
  return fallback
}
