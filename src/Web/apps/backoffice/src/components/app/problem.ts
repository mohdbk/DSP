import { ApiError } from '@/shared'

/** Text for an error (RFC 7807 ProblemDetails when available), e.g. for toasts. */
export function problemText(error: unknown, fallback: string): string {
  if (error instanceof ApiError) return [error.problem.title, error.problem.detail].filter(Boolean).join(' — ') || fallback
  if (error instanceof Error) return error.message || fallback
  return fallback
}
