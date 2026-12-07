import { AegovButton, AegovLink } from '@aegov/designsystem-react'
import { formatPageTitle, useLocale, localePath } from '@dsp/shared'
import { ErrorPage, PageContainer, WarningIcon } from '@dsp/ui'
import { useErrorLinks } from './errorLinks'
import { useEffect } from 'react'
import { useRouteError } from 'react-router'

/**
 * Router error element: replaces React Router's developer error screen with a calm, bilingual page and a
 * way to recover (reload or go home). The error is still logged for diagnostics.
 */
export function RouteError() {
  const { t } = useLocale()
  const error = useRouteError()
  const links = useErrorLinks()
  useEffect(() => {
    console.error(error)
  }, [error])
  // Rendered outside the app layout (and its title provider): name the error in the tab directly.
  useEffect(() => {
    document.title = formatPageTitle(t, t('common.errorTitle'))
  }, [t])
  return (
    <PageContainer as="main" id="main-content">
      <ErrorPage
        title={t('common.errorTitle')}
        icon={<WarningIcon weight="duotone" className="size-16" />}
        links={links}
        linksTitle={t('notFound.helpful')}
        actions={
          <>
            <AegovButton onAegovButtonClick={() => window.location.reload()}>{t('common.reload')}</AegovButton>
            <AegovLink href={localePath('/')} appearance="outline" variant="neutral-max">
              {t('common.goHome')}
            </AegovLink>
          </>
        }
      >
        {t('common.errorText')}
      </ErrorPage>
    </PageContainer>
  )
}
