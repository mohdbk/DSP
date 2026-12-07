import { AegovBreadcrumbs, AegovBreadcrumbsItem, AegovButton, AegovButtonGroup, AegovLink } from '@aegov/designsystem-react'
import { AUDIENCES, listQuery, useAsync, useLocale, useServerList, usePlaceholders, type ServiceSummary, type Topic, localePath } from '@dsp/shared'
import { EmptyState, GridIcon, Loadable, MagnifyingGlassMinusIcon, PageContainer, PhoneIcon, RowsIcon, Surface, cn, useEnterOnce } from '@dsp/ui'
import { useSearchParams } from 'react-router'
import { useTopics } from '../catalog/hooks'
import { placeholderServices, placeholderTopics } from '../catalog/placeholders'
import { catalog } from '../catalog/source'
import { LoadProblem } from '../components/LoadProblem'
import { FacetFilter, ListPagination, ListSearch, ListSort, ListStatus, SegmentedFilter } from '../components/ListControls'
import { ServiceCard, ServiceRow } from '../components/ServiceCard'
import { TopicLink } from '../components/TopicLink'
import { normalizeSearch } from '../lib/searchText'

const PAGE_SIZE = 24

/** Display names stored in another case (migrated data) shown in sentence case, without touching acronyms (UAE, SME). */
function sentenceCase(text: string) {
  return text.replace(/(?<=\s)([A-Z])([a-z]+)\b/g, (_word, first: string, rest: string) => first.toLowerCase() + rest)
}

/**
 * Service catalogue on the shared server-side list: search (spacing variants and synonyms are matched by the server),
 * topic chips and an audience control with live facet counts, sorting, active-filter chips and pagination. All state
 * is in the URL, so a filtered catalogue can be shared.
 */
export default function Catalogue() {
  const { t, l } = useLocale()
  const [params, setParams] = useSearchParams()
  const view = params.get('view') === 'list' ? 'list' : 'grid'
  const list = useServerList<ServiceSummary>((q, signal) => catalog.listServices(q, signal), {
    defaults: { sort: ['-popularity', 'name'], pageSize: PAGE_SIZE, facets: ['topic', 'audience'] },
  })
  const topics = useTopics()
  const topicsPending = topics.loading && !topics.data
  const topicShapes = usePlaceholders<Topic>('topics', topics.data, () => placeholderTopics(8), { remember: true })
  const topicList = topics.data ?? (topicsPending ? topicShapes : [])
  const totalServices = topicList.reduce((n, tp) => n + tp.serviceCount, 0)
  const topicName = (slug: string) => {
    const tp = topics.data?.find((x) => x.slug === slug)
    return tp ? sentenceCase(l(tp.name)) : slug
  }

  // First load: the real cards drawn as auto skeletons from the last unfiltered result's shape (no layout shift).
  const firstLoad = list.loading && !list.data
  // Cards enter with the first results only; later searches, filters and pages show at once.
  const enterOnce = useEnterOnce(!firstLoad)
  const shapes = usePlaceholders<ServiceSummary>('catalogue', list.data && !list.query.q && !Object.keys(list.query.filters).length ? list.data.items : undefined, () => placeholderServices(8), { remember: true })
  const items = list.data?.items ?? (firstLoad ? shapes : [])
  const empty = !!list.data && list.data.totalCount === 0

  // No results: suggest the most requested services and topics whose name matches what was typed.
  const suggestions = useAsync(
    (signal) => (empty ? catalog.listServices(listQuery({ filters: { isMostRequested: ['true'] }, pageSize: 4, sort: ['name'] }), signal) : Promise.resolve(null)),
    `catalogue-suggest:${empty}`,
  )
  const typed = normalizeSearch(list.query.q)
  const matchingTopics = typed ? (topics.data ?? []).filter((tp) => normalizeSearch(l(tp.name)).includes(typed) || typed.includes(normalizeSearch(l(tp.name)))) : []

  const setView = (v: 'grid' | 'list') => {
    const next = new URLSearchParams(params)
    if (v === 'list') next.set('view', 'list')
    else next.delete('view')
    setParams(next, { replace: true })
  }

  return (
    <main id="main-content">
      <PageContainer className="pt-4 pb-6">
        <AegovBreadcrumbs separator="chevron">
          <AegovBreadcrumbsItem href={localePath('/')}>{t('nav.home')}</AegovBreadcrumbsItem>
          <AegovBreadcrumbsItem>{t('catalogue.title')}</AegovBreadcrumbsItem>
        </AegovBreadcrumbs>
        <h1 className="mt-6 text-h4 leading-tight font-bold tracking-tight text-balance text-aeblack-800 sm:text-h3">{t('catalogue.title')}</h1>
        <Loadable loading={topicsPending}>
          <p className="mt-3 max-w-3xl text-lg text-aeblack-600">{t('catalogue.lead', { services: totalServices, topics: topicList.length })}</p>
        </Loadable>

        <div className="mt-7">
          <Surface className="flex flex-col gap-5">
            <div className="flex flex-wrap items-end gap-4">
              <ListSearch list={list} id="catalogue-search" label={t('search.site')} placeholder={t('search.placeholder')} />
              <ListSort
                list={list}
                id="catalogue-sort"
                options={[
                  { value: '-popularity,name', label: t('catalogue.sortPopular') },
                  { value: 'name', label: t('catalogue.sortName') },
                ]}
              />
            </div>
            <div className="flex flex-col gap-5 border-t border-aeblack-100 pt-5">
              <Loadable loading={topicsPending}>
                <FacetFilter list={list} field="topic" label={t('catalogue.topicFilter')} options={topicList.map((tp) => ({ value: tp.slug, label: sentenceCase(l(tp.name)) }))} />
              </Loadable>
              {/* Audience: a segmented control from sm up; wrapping chips on phones (AEGOV button groups never wrap). */}
              <div className="hidden sm:block">
                <SegmentedFilter list={list} field="audience" label={t('catalogue.audienceFilter')} allLabel={t('audience.all')} options={AUDIENCES.map((a) => ({ value: a, label: t(`audience.${a}`) }))} />
              </div>
              <div className="sm:hidden">
                <FacetFilter list={list} field="audience" single label={t('catalogue.audienceFilter')} options={AUDIENCES.map((a) => ({ value: a, label: t(`audience.${a}`) }))} />
              </div>
            </div>
          </Surface>
        </div>
      </PageContainer>

      <div className="z-20 border-y border-aeblack-100 bg-whitely-200/90 py-2.5 backdrop-blur-md sm:sticky sm:top-sticky">
        <PageContainer>
          <ListStatus
            list={list}
            labelFor={(field, value) => (field === 'topic' ? topicName(value) : field === 'audience' ? t(`audience.${value}`) : value)}
            extra={
              <AegovButtonGroup role="group" aria-label={t('catalogue.view')}>
                {([
                  { id: 'grid', label: t('catalogue.grid'), Icon: GridIcon },
                  { id: 'list', label: t('catalogue.list'), Icon: RowsIcon },
                ] as const).map((o) => (
                  <AegovButton key={o.id} className="min-h-11" size="sm" appearance={o.id === view ? 'solid' : 'outline'} variant={o.id === view ? 'primary' : 'neutral-min'} aria-pressed={o.id === view ? 'true' : 'false'} aria-label={o.label} onAegovButtonClick={() => setView(o.id)}>
                    <o.Icon className="size-4" />
                    <span className="max-sm:sr-only">{o.label}</span>
                  </AegovButton>
                ))}
              </AegovButtonGroup>
            }
          />
        </PageContainer>
      </div>

      <PageContainer className="pt-6 pb-16">
        <LoadProblem error={list.error ?? topics.error} reload={list.reload} notFoundTitle={t('catalogue.noResults')} backHref="/" backLabel={t('common.goHome')} />

        {empty && !list.error && (
          <div className="flex flex-col gap-10">
            <EmptyState
              icon={<MagnifyingGlassMinusIcon weight="duotone" className="size-9" />}
              title={t('catalogue.noResults')}
              actions={
                <>
                  <AegovButton appearance="outline" variant="primary" onAegovButtonClick={() => (list.setSearch(''), list.setQuery({ q: '', filters: {} }))}>
                    {t('lists.clearAll')}
                  </AegovButton>
                  <AegovLink href="tel:8001222" appearance="link" variant="neutral-max">
                    <PhoneIcon className="size-4" />
                    {t('catalogue.contactUs')}
                  </AegovLink>
                </>
              }
            >
              {t('catalogue.noResultsHint')}
            </EmptyState>
            {matchingTopics.length > 0 && (
              <section aria-labelledby="matching-topics">
                <h2 id="matching-topics" className="mb-4 text-xl font-bold text-aeblack-800">
                  {t('catalogue.matchingTopics')}
                </h2>
                <ul className={cn('stagger-children grid grid-cols-1 gap-3 sm:grid-cols-topics', enterOnce)}>
                  {matchingTopics.map((tp) => (
                    <li key={tp.slug} className="min-w-0">
                      <TopicLink topic={tp} />
                    </li>
                  ))}
                </ul>
              </section>
            )}
            {!!suggestions.data?.items.length && (
              <section aria-labelledby="popular-instead">
                <h2 id="popular-instead" className="mb-4 text-xl font-bold text-aeblack-800">
                  {t('catalogue.popularInstead')}
                </h2>
                <ul className={cn('stagger-children grid gap-4 grid-cols-cards', enterOnce)}>
                  {suggestions.data.items.map((s) => (
                    <li key={s.id} className="min-w-0">
                      <ServiceCard service={s} />
                    </li>
                  ))}
                </ul>
              </section>
            )}
          </div>
        )}

        {/* Results heading keeps the outline h1 → h2 → card h3. */}
        <h2 className="sr-only">{t('catalogue.resultsHeading')}</h2>
        {firstLoad && <p role="status" className="sr-only">{t('common.loading')}</p>}
        <Loadable loading={firstLoad}>
          {items.length > 0 && (
            <ul
              className={cn(
                'stagger-children grid gap-4 transition-opacity duration-200',
                enterOnce,
                view === 'grid' ? 'grid-cols-cards' : 'grid-cols-1 md:grid-cols-2 md:gap-2.5',
                list.loading && !firstLoad && 'opacity-60',
              )}
            >
              {items.map((s, i) => (
                <li key={firstLoad ? i : s.id} className="min-w-0">
                  {view === 'grid' ? <ServiceCard service={s} /> : <ServiceRow service={s} />}
                </li>
              ))}
            </ul>
          )}
        </Loadable>
        <ListPagination list={list} />
      </PageContainer>
    </main>
  )
}
