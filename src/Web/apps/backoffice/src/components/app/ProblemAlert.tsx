import { ApiError, useLocale } from '@/shared'
import { WarningCircleIcon } from '@phosphor-icons/react'
import { useEffect, useRef, type ReactNode } from 'react'
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { cn } from '@/lib/utils'

/** A form field the summary can link to: its label and the id of its input. */
export type SummaryField = { label: string; id: string }

/**
 * Error callout (shadcn Alert, destructive) for a failed request. The title is the app's own (translated); the server's
 * detail is already in the reader's language. Field errors are listed as links to their fields (`fields`: server field
 * path → label and input id), so the reader sees every problem at once and can jump to each; errors on paths the form
 * does not show are listed as they are. With `focus`, the callout takes focus when it appears (after a submit).
 */
export function ProblemAlert({
  error,
  actions,
  className,
  hideFieldErrors,
  fields,
  focus,
}: {
  error: unknown
  actions?: ReactNode
  className?: string
  hideFieldErrors?: boolean
  fields?: Record<string, SummaryField>
  focus?: boolean
}) {
  const { t, languages } = useLocale()
  const ref = useRef<HTMLDivElement>(null)
  useEffect(() => {
    if (error && focus) ref.current?.focus()
  }, [error, focus])
  /** "names/ar" on a field given per language: the field's Arabic input, named with the language. */
  const languageField = (path: string): SummaryField | undefined => {
    const cut = path.lastIndexOf('/')
    const parent = cut > 0 ? fields?.[path.slice(0, cut)] : undefined
    const language = languages.find((x) => x.code === path.slice(cut + 1))
    return parent && language ? { label: `${parent.label} (${language.nativeName})`, id: `${parent.id}-${language.code}` } : undefined
  }
  if (!error) return null
  let detail: string | undefined
  let items: { text: string; href?: string }[] = []
  if (error instanceof ApiError) {
    detail = error.problem.detail
    if (error.problem.errors && !hideFieldErrors) {
      items = Object.entries(error.problem.errors).flatMap(([key, messages]) => {
        const path = key.replace(/^\//, '').replace(/\./g, '/')
        const field = fields?.[path] ?? languageField(path)
        return messages.map((m) => (field ? { text: `${field.label}: ${m}`, href: `#${field.id}` } : { text: m }))
      })
      if (items.length === 1 && items[0].text === detail) items = []
    }
  } else if (error instanceof Error) {
    detail = error.message
  }
  return (
    <Alert ref={ref} tabIndex={-1} variant="destructive" className={cn('my-4 outline-none', className)}>
      <WarningCircleIcon aria-hidden="true" />
      <AlertTitle>{t('common.errorTitle')}</AlertTitle>
      {(detail || items.length > 0 || actions) && (
        <AlertDescription>
          {detail && <p>{detail}</p>}
          {items.length > 0 && (
            <ul className="list-disc ps-5">
              {items.map((e, i) => (
                <li key={i}>
                  {e.href ? (
                    <a
                      href={e.href}
                      className="rounded-sm underline decoration-current/40 decoration-1 underline-offset-4 transition-colors hover:decoration-current focus-visible:decoration-current focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-destructive"
                      onClick={(ev) => {
                        const id = e.href!.slice(1)
                        // A field in several languages has one input per language (`${id}-en`): go to the first.
                        const target = document.getElementById(id) ?? document.querySelector<HTMLElement>(`[id^="${CSS.escape(id)}-"]:is(input, textarea, select, button)`)
                        if (!target) return
                        ev.preventDefault()
                        target.focus()
                        target.scrollIntoView({ block: 'center' })
                      }}
                    >
                      {e.text}
                    </a>
                  ) : (
                    e.text
                  )}
                </li>
              ))}
            </ul>
          )}
          {actions && <div className="mt-2 flex flex-wrap gap-2">{actions}</div>}
        </AlertDescription>
      )}
    </Alert>
  )
}
