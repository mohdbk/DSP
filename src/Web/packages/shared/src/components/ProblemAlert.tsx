import { AegovCallout } from '@aegov/designsystem-react'
import type { ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { ApiError } from '../api/client'

/**
 * Shows an error (RFC 7807 ProblemDetails when available) in an AEGOV error callout: the app's translated title, the
 * server's detail and field messages (written in the reader's language, Accept-Language).
 */
export function ProblemAlert({ error, actions, className, hideFieldErrors }: { error: unknown; actions?: ReactNode; className?: string; hideFieldErrors?: boolean }) {
  const { t, i18n } = useTranslation()
  if (!error) return null
  let title = t('common.errorTitle')
  let detail: string | undefined
  let fieldErrors: string[] = []
  if (error instanceof ApiError && error.status === 0) {
    // Network failure (no HTTP response): a localised, actionable message instead of the browser's "Failed to fetch".
    title = t('common.networkTitle')
    detail = t('common.networkText')
  } else if (error instanceof ApiError) {
    // The server's title is English and generic; its detail and field messages come in the reader's language.
    detail = error.problem.detail
    if (error.problem.errors && !hideFieldErrors) fieldErrors = Object.values(error.problem.errors).flat()
    // Known error codes have translated text ("problem.<code>"); the server's English wording is the fallback.
    const code = error.problem.code
    if (code && i18n.exists(`problem.${code}.detail`)) {
      title = t(`problem.${code}.title`, { defaultValue: title })
      detail = t(`problem.${code}.detail`)
      fieldErrors = []
    }
  } else if (error instanceof Error) {
    detail = error.message
  }
  return (
    <AegovCallout key={`${title}|${detail ?? ''}|${fieldErrors.length}|${actions ? 1 : 0}`} variant="error" className={className ?? 'my-6 block'} role="alert">
      <p className="font-semibold">{title}</p>
      {detail && <p>{detail}</p>}
      {fieldErrors.length > 0 && (
        <ul className="mt-1 list-disc ps-5">
          {fieldErrors.map((e, i) => (
            <li key={i}>{e}</li>
          ))}
        </ul>
      )}
      {actions && <div slot="actions">{actions}</div>}
    </AegovCallout>
  )
}
