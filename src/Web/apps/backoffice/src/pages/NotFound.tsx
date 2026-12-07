import { useLocale } from '@/shared'
import { CompassIcon, HouseIcon } from '@phosphor-icons/react'
import { Link } from 'react-router'
import { EmptyState, Page } from '@/components/app/Page'
import { Button } from '@/components/ui/button'

export default function NotFound() {
  const { t } = useLocale()
  return (
    <Page>
      <h1 className="sr-only">{t('common.notFound')}</h1>
      <EmptyState
        icon={CompassIcon}
        title={t('common.notFound')}
        description={t('common.notFoundText')}
        className="py-16"
        action={
          <Button asChild>
            <Link to="/">
              <HouseIcon aria-hidden="true" />
              {t('common.goHome')}
            </Link>
          </Button>
        }
      />
    </Page>
  )
}
