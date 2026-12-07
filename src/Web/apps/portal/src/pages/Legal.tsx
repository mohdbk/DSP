import { AegovBreadcrumbs, AegovBreadcrumbsItem, AegovCallout, AegovLink } from '@aegov/designsystem-react'
import { useLocale, AccessibilitySettings, localePath } from '@dsp/shared'
import { CheckIcon, ClockIcon, EmailIcon, Fact, PageContainer, PageHeader, Panel, PhoneIcon, Surface } from '@dsp/ui'
import { useTopics } from '../catalog/hooks'

type Kind = 'accessibility' | 'privacy' | 'terms' | 'sitemap'

/** Date the policy texts were last reviewed (shown as "Last updated"). */
const UPDATED = '2026-12-01'

/** Contact card shown beside every policy page (trust: a real way to reach the ministry). */
function HelpAside() {
  const { t, formatDate } = useLocale()
  return (
    <aside className="stagger-children flex flex-col gap-4">
      <Fact label={t('legal.lastUpdated')} icon={ClockIcon}>
        {formatDate(UPDATED)}
      </Fact>
      <Panel id="legal-help" title={t('legal.needHelp')}>
        <p className="text-aeblack-600">{t('legal.needHelpText')}</p>
        <ul className="mt-4 flex flex-col gap-2">
          <li>
            <AegovLink href="tel:8001222" isBold={false} extraClass="inline-flex min-h-11 items-center gap-2.5">
              <PhoneIcon className="size-5" />
              <span dir="ltr">{t('legal.call')}</span>
            </AegovLink>
          </li>
          <li>
            <AegovLink href="mailto:info@economy.ae" isBold={false} extraClass="inline-flex min-h-11 items-center gap-2.5">
              <EmailIcon className="size-5" />
              {t('legal.email')}
            </AegovLink>
          </li>
        </ul>
      </Panel>
    </aside>
  )
}

function AccessibilityBody() {
  const { t, formatDate } = useLocale()
  const features = ['featureTextSize', 'featureContrast', 'featureMotion', 'featureKeyboard', 'featureLanguage', 'featureReader'] as const
  return (
    <div className="flex flex-col gap-10">
      <section aria-labelledby="a11y-commitment">
        <h2 id="a11y-commitment" className="mb-3 text-xl font-bold text-aeblack-800">{t('legal.commitment')}</h2>
        <p>{t('legal.accessibilityBody')}</p>
      </section>
      <section aria-labelledby="a11y-settings">
        <h2 id="a11y-settings" className="mb-3 text-xl font-bold text-aeblack-800">{t('a11y.title')}</h2>
        <p className="mb-5 text-aeblack-600">{t('legal.settingsIntro')}</p>
        <AccessibilitySettings />
      </section>
      <section aria-labelledby="a11y-features">
        <h2 id="a11y-features" className="mb-3 text-xl font-bold text-aeblack-800">{t('legal.features')}</h2>
        <ul className="flex flex-col gap-3">
          {features.map((f) => (
            <li key={f} className="flex items-start gap-3">
              <span aria-hidden="true" className="mt-0.5 grid size-6 shrink-0 place-items-center rounded-full bg-success-soft text-success">
                <CheckIcon className="size-4" />
              </span>
              <span>{t(`legal.${f}`)}</span>
            </li>
          ))}
        </ul>
      </section>
      <section aria-labelledby="a11y-status">
        <h2 id="a11y-status" className="mb-3 text-xl font-bold text-aeblack-800">{t('legal.conformanceTitle')}</h2>
        <p>{t('legal.conformanceText')}</p>
      </section>
      <section aria-labelledby="a11y-limits">
        <h2 id="a11y-limits" className="mb-3 text-xl font-bold text-aeblack-800">{t('legal.limitationsTitle')}</h2>
        <ul className="flex list-disc flex-col gap-2 ps-5">
          {(['limitExternal', 'limitPdf', 'limitMigrated'] as const).map((k) => (
            <li key={k}>{t(`legal.${k}`)}</li>
          ))}
        </ul>
      </section>
      <section aria-labelledby="a11y-method">
        <h2 id="a11y-method" className="mb-3 text-xl font-bold text-aeblack-800">{t('legal.methodTitle')}</h2>
        <p>{t('legal.methodText', { date: formatDate(UPDATED) })}</p>
      </section>
      <section aria-labelledby="a11y-feedback">
        <h2 id="a11y-feedback" className="mb-3 text-xl font-bold text-aeblack-800">{t('legal.feedback')}</h2>
        <p>{t('legal.feedbackText')}</p>
        <p className="mt-4">
          <AegovLink href={`mailto:info@economy.ae?subject=${encodeURIComponent(t('legal.feedbackSubject'))}`} appearance="outline" variant="primary">
            <EmailIcon className="size-5" />
            {t('legal.feedbackAction')}
          </AegovLink>
        </p>
        <p className="mt-4">{t('legal.escalationText')}</p>
      </section>
    </div>
  )
}

function Sitemap() {
  const { t, l } = useLocale()
  const topics = useTopics()
  const groups: Array<{ id: string; title: string; links: Array<[string, string]> }> = [
    { id: 'services', title: t('legal.groupServices'), links: [['/', t('nav.home')], ['/services', t('nav.services')]] },
    { id: 'account', title: t('legal.groupAccount'), links: [['/applications', t('nav.myApplications')], ['/notifications', t('nav.notifications')]] },
    { id: 'help', title: t('legal.groupHelp'), links: [['/accessibility', t('legal.accessibilityTitle')], ['/privacy', t('legal.privacyTitle')], ['/terms', t('legal.termsTitle')]] },
  ]
  return (
    <div className="flex flex-col gap-8">
      <div className="stagger-children grid grid-cols-1 gap-4 md:grid-cols-3">
        {groups.map((g) => (
          <Panel key={g.id} id={`sitemap-${g.id}`} title={g.title}>
            <ul className="flex flex-col gap-1">
              {g.links.map(([href, label]) => (
                <li key={href}>
                  <AegovLink href={localePath(href)} isBold={false} extraClass="inline-flex min-h-10 items-center">
                    {label}
                  </AegovLink>
                </li>
              ))}
            </ul>
          </Panel>
        ))}
      </div>
      {(topics.data?.length ?? 0) > 0 && (
        <Panel id="sitemap-topics" title={t('legal.allTopics')}>
          <ul className="grid grid-cols-1 gap-x-6 gap-y-1 sm:grid-cols-2 lg:grid-cols-3">
            {topics.data!.map((tp) => (
              <li key={tp.slug}>
                <AegovLink href={localePath(`/services?f.topic=${encodeURIComponent(tp.slug)}`)} isBold={false} extraClass="inline-flex min-h-10 items-center">
                  {l(tp.name)}
                </AegovLink>
              </li>
            ))}
          </ul>
        </Panel>
      )}
    </div>
  )
}

/** Required government pages: accessibility statement, privacy, terms (placeholders until the ministry publishes the text) and sitemap. */
export default function Legal({ kind }: { kind: Kind }) {
  const { t } = useLocale()
  const title = kind === 'sitemap' ? t('legal.sitemap') : t(`legal.${kind}Title`)
  return (
    <PageContainer as="main" id="main-content" className="pt-4 pb-16">
      <AegovBreadcrumbs key={kind} separator="chevron">
        <AegovBreadcrumbsItem href={localePath('/')}>{t('nav.home')}</AegovBreadcrumbsItem>
        <AegovBreadcrumbsItem>{title}</AegovBreadcrumbsItem>
      </AegovBreadcrumbs>
      <PageHeader className="mt-6" title={title} lead={kind === 'sitemap' ? t('legal.sitemapLead') : t(`legal.${kind}Lead`)} />
      {kind === 'sitemap' ? (
        <Sitemap />
      ) : (
        <div className="grid grid-cols-1 gap-8 lg:grid-cols-main-aside">
          <Surface className="max-w-none text-lg leading-relaxed text-aeblack-600">
            {kind === 'accessibility' ? (
              <AccessibilityBody />
            ) : (
              <AegovCallout variant="info" className="block">
                {t('legal.placeholder')}
              </AegovCallout>
            )}
          </Surface>
          <HelpAside />
        </div>
      )}
    </PageContainer>
  )
}
