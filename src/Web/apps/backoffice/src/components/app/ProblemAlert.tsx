import { ApiError, useLocale } from '@/shared'
import { WarningCircleIcon } from '@phosphor-icons/react'
import type { ReactNode } from 'react'
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { cn } from '@/lib/utils'


/** Error callout (shadcn Alert, destructive) with ProblemDetails title, detail and field errors. */
export function ProblemAlert({ error, actions, className, hideFieldErrors }: { error: unknown; actions?: ReactNode; className?: string; hideFieldErrors?: boolean }) {
  const { t } = useLocale()
  if (!error) return null
  let title = t('common.errorTitle')
  let detail: string | undefined
  let fieldErrors: string[] = []
  if (error instanceof ApiError) {
    title = error.problem.title || title
    detail = error.problem.detail
    if (error.problem.errors && !hideFieldErrors) fieldErrors = Object.entries(error.problem.errors).flatMap(([k, v]) => v.map((m) => (k && !m.includes(k) ? `${k}: ${m}` : m)))
  } else if (error instanceof Error) {
    detail = error.message
  }
  return (
    <Alert variant="destructive" className={cn('my-4', className)}>
      <WarningCircleIcon aria-hidden="true" />
      <AlertTitle>{title}</AlertTitle>
      {(detail || fieldErrors.length > 0 || actions) && (
        <AlertDescription>
          {detail && <p>{detail}</p>}
          {fieldErrors.length > 0 && (
            <ul className="list-disc ps-5">
              {fieldErrors.map((e, i) => (
                <li key={i}>{e}</li>
              ))}
            </ul>
          )}
          {actions && <div className="mt-2 flex flex-wrap gap-2">{actions}</div>}
        </AlertDescription>
      )}
    </Alert>
  )
}
