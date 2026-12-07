import { useLocale } from '@/shared'
import { CoinsIcon, GlobeIcon, TranslateIcon } from '@phosphor-icons/react'
import { useSearchParams } from 'react-router'
import { P } from '@/access/permissions'
import { useAccess } from '@/access/useAccess'
import { Page, PageHeader } from '@/components/app/Page'
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { Currencies } from './Currencies'
import { Languages } from './Languages'
import { Translations } from './Translations'

/** Languages & translations (Localization service): enabled languages, currencies, UI strings and notification templates. */
export default function LocalizationAdmin() {
  const { t } = useLocale()
  const { has } = useAccess()
  const [params, setParams] = useSearchParams()
  const tab = params.get('tab') === 'languages' ? 'languages' : params.get('tab') === 'currencies' ? 'currencies' : 'translations'
  const canEdit = has(P.localizationEdit)
  return (
    <Page>
      <PageHeader title={t('nav.localization')} description={t('l10n.lead')} />
      <Tabs value={tab} onValueChange={(v) => setParams({ tab: v })}>
        <TabsList>
          <TabsTrigger value="translations">
            <TranslateIcon aria-hidden="true" />
            {t('l10n.translations')}
          </TabsTrigger>
          <TabsTrigger value="languages">
            <GlobeIcon aria-hidden="true" />
            {t('l10n.languages')}
          </TabsTrigger>
          <TabsTrigger value="currencies">
            <CoinsIcon aria-hidden="true" />
            {t('currencies.title')}
          </TabsTrigger>
        </TabsList>
        <TabsContent value="translations" className="mt-4">
          <Translations canEdit={canEdit} />
        </TabsContent>
        <TabsContent value="languages" className="mt-4">
          <Languages canEdit={canEdit} />
        </TabsContent>
        <TabsContent value="currencies" className="mt-4">
          <Currencies canEdit={canEdit} />
        </TabsContent>
      </Tabs>
    </Page>
  )
}
