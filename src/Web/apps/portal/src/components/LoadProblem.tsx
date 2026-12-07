import { AegovButton, AegovLink } from '@aegov/designsystem-react'
import { ApiError, ProblemAlert, useLocale, usePageTitle, localePath } from '@dsp/shared'
import { CompassIcon, ErrorPage } from '@dsp/ui'
import { useErrorLinks } from './errorLinks'

/**
 * How a page reports a failed load:
 * - not found / not yours (404, 403): a proper not-found page with a way back, never a raw id;
 * - other client errors (4xx): the problem, without "Try again" (repeating the request cannot help);
 * - server or network errors: the problem with "Try again".
 */
export function LoadProblem({ error, reload, notFoundTitle, notFoundText, backHref, backLabel, className }: {
  error: unknown
  reload: () => void
  notFoundTitle: string
  notFoundText?: string
  backHref: string
  backLabel: string
  className?: string
}) {
  const { t } = useLocale()
  const links = useErrorLinks()
  const status = error instanceof ApiError ? error.status : 0
  // The tab names the problem, not the page that failed to load.
  usePageTitle(error ? (status === 404 || status === 403 ? notFoundTitle : t('common.errorTitle')) : undefined, { error: true })
  if (!error) return null
  if (status === 404 || status === 403) {
    return (
      <ErrorPage
        code={404}
        title={notFoundTitle}
        icon={<CompassIcon weight="duotone" className="size-16" />}
        links={links}
        linksTitle={t('notFound.helpful')}
        actions={
          <AegovLink href={localePath(backHref)} appearance="solid" variant="primary">
            {backLabel}
          </AegovLink>
        }
      >
        {notFoundText ?? t('common.notFoundText')}
      </ErrorPage>
    )
  }
  const retryable = status === 0 || status >= 500
  return (
    <ProblemAlert
      error={error}
      className={className}
      actions={retryable ? <AegovButton appearance="outline" onAegovButtonClick={reload}>{t('common.retry')}</AegovButton> : undefined}
    />
  )
}
