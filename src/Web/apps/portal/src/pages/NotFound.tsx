import { AegovLink } from '@aegov/designsystem-react'
import { useLocale, localePath } from '@dsp/shared'
import { CompassIcon, ErrorPage, PageContainer, SearchIcon } from '@dsp/ui'
import { useErrorLinks } from '../components/errorLinks'

/** 404: friendly message with a way forward (service search), a way back (home) and pages that might help. */
export default function NotFound() {
  const { t } = useLocale()
  const links = useErrorLinks()
  return (
    <PageContainer as="main" id="main-content">
      <ErrorPage
        code={404}
        title={t('common.notFound')}
        icon={<CompassIcon weight="duotone" className="size-16" />}
        links={links}
        linksTitle={t('notFound.helpful')}
        actions={
          <>
            <AegovLink href={localePath('/services')} appearance="solid" variant="primary">
              <SearchIcon className="size-5" />
              {t('notFound.searchServices')}
            </AegovLink>
            <AegovLink href={localePath('/')} appearance="outline" variant="neutral-max">
              {t('common.goHome')}
            </AegovLink>
          </>
        }
      >
        {t('common.notFoundText')}
      </ErrorPage>
    </PageContainer>
  )
}
