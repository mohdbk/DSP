import { AegovButton, AegovButtonGroup, AegovInput, AegovLink } from '@aegov/designsystem-react'
import { AUDIENCES, ProblemAlert, useLocale, usePlaceholders, type ServiceSummary, type Topic, localePath } from '@dsp/shared'
import {
  ArrowEndIcon,
  Loadable,
  FileTextIcon,
  PageContainer,
  Panel,
  SearchIcon,
  SectionHead,
  SectionTitle,
  Surface,
  TrayIcon,
} from '@dsp/ui'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { useServiceQuery, useTopics } from '../catalog/hooks'
import { AccountStrip } from '../components/AccountStrip'
import { HeroCarousel } from '../components/HeroCarousel'
import { placeholderServices, placeholderTopics } from '../catalog/placeholders'
import { ServiceCard, ServiceRow } from '../components/ServiceCard'
import { TopicLink } from '../components/TopicLink'
import { TopicIcon } from '../components/TopicIcon'

const stepIcons = { s1: SearchIcon, s2: FileTextIcon, s3: TrayIcon } as const

/** Home: hero card with search and media carousel, most requested + topics, services for you, three steps to apply. */
export default function Home() {
  const { t, l } = useLocale()
  const navigate = useNavigate()
  const [query, setQuery] = useState('')
  const [audience, setAudience] = useState<(typeof AUDIENCES)[number]>('individuals')
  const topics = useTopics()
  // Five cards: most requested first (server order), then the rest; the total feeds the hero's service count.
  const services = useServiceQuery({ sort: ['-popularity', 'name'], pageSize: 5 })
  // Loading = the same sections and components, drawn as auto skeletons from auto placeholders (the last catalogue
  // response's shape, or generated ones on a first visit), so nothing moves when the data arrives.
  const pending = services.loading && !services.data
  const topicsPending = topics.loading && !topics.data
  const serviceShapes = usePlaceholders<ServiceSummary>('home-services', services.data?.items, () => placeholderServices(5), { remember: true })
  const topicShapes = usePlaceholders<Topic>('topics', topics.data, () => placeholderTopics(4), { remember: true })
  const all = pending ? serviceShapes : (services.data?.items ?? [])
  const topicList = topicsPending ? topicShapes : (topics.data ?? [])
  const popular = all.slice(0, 5)
  const quick = popular.slice(0, 4)

  const search = (q: string) => navigate(`/services${q.trim() ? `?q=${encodeURIComponent(q.trim())}` : ''}`)

  return (
    <main id="main-content">
      <AccountStrip />
      {/* Hero: search beside the media carousel, in one card */}
      <PageContainer as="section" className="pt-3 lg:pt-6" aria-labelledby="hero-title">
        <Surface className="grid grid-cols-1 gap-6 lg:grid-cols-hero lg:gap-10">
          <div className="flex flex-col justify-center gap-7 sm:p-4 lg:p-6">
            <div className="flex flex-col gap-4">
              <h1 id="hero-title" className="max-w-xl text-h4 font-bold tracking-tight text-balance text-aeblack-800 sm:text-h3">
                {t('home.heroTitle')} <span className="text-primary-700">{t('home.heroTitleAccent')}</span>
              </h1>
              <p className="max-w-xl text-lg text-aeblack-600">{t('home.heroLead')}</p>
            </div>
            <form
              role="search"
              aria-label={t('search.site')}
              className="flex w-full max-w-2xl flex-col gap-3 sm:flex-row sm:items-center"
              onSubmit={(e) => {
                e.preventDefault()
                search(query)
              }}
            >
              <AegovInput fieldId="hero-search" type="search" size="lg" value={query} placeholder={t('search.placeholder')} aria-label={t('search.site')} className="min-w-0 flex-1" onAegovInputChange={(e) => setQuery(e.detail.value)}>
                <SearchIcon slot="icon-start" className="size-5 text-primary-700" />
              </AegovInput>
              <AegovButton type="submit" size="lg">
                {t('search.submit')}
                <ArrowEndIcon className="size-5" />
              </AegovButton>
            </form>
            {quick.length > 0 && (
              <div className="flex flex-col gap-2.5">
                <p id="popular-services" className="text-sm font-medium text-aeblack-500">{t('home.popularServices')}</p>
                <Loadable loading={pending}>
                  <ul className="flex flex-wrap gap-2" aria-labelledby="popular-services">
                    {quick.map((s, i) => (
                      <li key={pending ? i : s.id} className="min-w-0 max-w-full">
                        <AegovLink href={localePath(`/services/${s.slug}`)} appearance="outline" variant="neutral-min" size="sm" isBold={false} className="block max-w-full" extraClass="max-w-full shrink! flex-nowrap! justify-start!">
                          <TopicIcon icon={s.icon} className="size-4 shrink-0 text-primary-700" />
                          <span className="min-w-0 truncate">{l(s.name)}</span>
                        </AegovLink>
                      </li>
                    ))}
                  </ul>
                </Loadable>
              </div>
            )}
          </div>

          {/* Media (inline end): back-office managed hero carousel; portrait media, cropped on phones. */}
          <HeroCarousel serviceCount={services.data?.totalCount} className="aspect-4/3 w-full sm:aspect-16/10 lg:aspect-auto lg:h-full lg:min-h-136" />
        </Surface>
      </PageContainer>

      {!!(services.error || topics.error) && (
        <PageContainer>
          <ProblemAlert error={services.error ?? topics.error} className="mt-8" />
        </PageContainer>
      )}

      {/* Services: most requested + browse by topic */}
      {all.length > 0 && (
        <PageContainer as="section" className="py-12 lg:py-20" aria-labelledby="home-services">
          <SectionHead
            id="home-services"
            title={t('more.servicesTitle')}
            lead={t('home.mostRequestedLead')}
            action={
              <AegovLink href={localePath('/services')}>
                {pending ? t('home.viewAll') : t('more.viewAllCount', { count: services.data?.totalCount ?? all.length })}
                <ArrowEndIcon className="size-4" />
              </AegovLink>
            }
          />
          {popular.length > 0 && (
            <>
              <SectionTitle level={3}>{popular.some((s) => s.isMostRequested) ? t('home.mostRequested') : t('home.featured')}</SectionTitle>
              {/* The most requested service as the large card; the next four as compact rows beside it, so both halves share one height. */}
              <div className="grid grid-cols-1 gap-4 lg:grid-cols-2" {...(pending ? { role: 'status', 'aria-label': t('common.loading') } : {})}>
                <Loadable loading={pending}>
                  <ServiceCard service={popular[0]} featured />
                </Loadable>
                {popular.length > 1 && (
                  <ul className="stagger-children flex flex-col gap-3">
                    {popular.slice(1).map((s, i) => (
                      <li key={pending ? i : s.id} className="min-w-0">
                        <Loadable loading={pending}>
                          <ServiceRow service={s} />
                        </Loadable>
                      </li>
                    ))}
                  </ul>
                )}
              </div>
            </>
          )}
          {topicList.length > 0 && (
            <>
              <SectionTitle level={3} className="mt-16">{t('home.browseByTopic')}</SectionTitle>
              <ul className="stagger-children grid grid-cols-1 gap-3 sm:grid-cols-topics">
                {topicList.map((topic, i) => (
                  <li key={topicsPending ? i : topic.slug} className="min-w-0">
                    <Loadable loading={topicsPending}>
                      <TopicLink topic={topic} />
                    </Loadable>
                  </li>
                ))}
              </ul>
            </>
          )}
        </PageContainer>
      )}

      {/* Services for you */}
      {all.length > 0 && (
        <div className="border-t border-aeblack-100">
          <PageContainer as="section" className="py-12 lg:py-20" aria-labelledby="for-you">
            <SectionHead id="for-you" className="mb-6" title={t('home.servicesForYou')} />
            {/* The same audience filter as the catalogue: gold for the current choice, light outlines for the rest. */}
            <div className="relative mb-6 max-w-full overflow-x-auto pb-1">
              <AegovButtonGroup role="group" aria-label={t('home.audience')}>
                {AUDIENCES.map((a) => (
                  <AegovButton
                    key={a}
                    className="min-h-11 whitespace-nowrap"
                    size="sm"
                    appearance={a === audience ? 'solid' : 'outline'}
                    variant={a === audience ? 'primary' : 'neutral-min'}
                    aria-pressed={a === audience ? 'true' : 'false'}
                    aria-controls="for-you-services"
                    onAegovButtonClick={() => setAudience(a)}
                  >
                    {t(`audience.${a}`)}
                  </AegovButton>
                ))}
              </AegovButtonGroup>
            </div>
            <div id="for-you-services">
              <AudienceServices key={audience} audience={audience} />
              <div className="mt-6">
                <AegovLink href={localePath(`/services?f.audience=${audience}`)}>
                  {t('more.allForAudience', { audience: t(`audience.${audience}`) })}
                  <ArrowEndIcon className="size-4" />
                </AegovLink>
              </div>
            </div>
          </PageContainer>
        </div>
      )}

      {/* Three steps to apply: numbered process, one card per step. */}
      <div className="border-t border-aeblack-100">
        <PageContainer as="section" className="py-12 lg:py-20" aria-labelledby="steps">
          <SectionHead id="steps" title={t('steps.title')} />
          <ol className="stagger-children grid grid-cols-1 gap-4 md:grid-cols-3">
            {(['s1', 's2', 's3'] as const).map((k, i) => (
              <li key={k} className="min-w-0">
                <Panel
                  id={`steps-${k}`}
                  level={3}
                  icon={stepIcons[k]}
                  title={t(`steps.${k}Title`)}
                  action={
                    <span aria-hidden="true" className="text-h4 leading-none font-bold text-primary-700 tabular-nums">
                      {String(i + 1).padStart(2, '0')}
                    </span>
                  }
                  className="h-full"
                >
                  <p className="text-aeblack-600">{t(`steps.${k}Text`)}</p>
                </Panel>
              </li>
            ))}
          </ol>
        </PageContainer>
      </div>
    </main>
  )
}

/** Six services for one audience, from the server (each tab asks only for what it shows). */
function AudienceServices({ audience }: { audience: string }) {
  const result = useServiceQuery({ filters: { audience: [audience] }, sort: ['-popularity', 'name'], pageSize: 6 })
  const pending = result.loading && !result.data
  const shapes = usePlaceholders<ServiceSummary>(`home-audience-${audience}`, result.data?.items, () => placeholderServices(6), { remember: true })
  const list = pending ? shapes : (result.data?.items ?? [])
  return (
    <ul className="stagger-children mt-6 grid grid-cols-1 gap-4 md:grid-cols-2 lg:grid-cols-3">
      {list.map((s, i) => (
        <li key={pending ? i : s.id} className="min-w-0">
          <Loadable loading={pending}>
            <ServiceRow service={s} />
          </Loadable>
        </li>
      ))}
    </ul>
  )
}
