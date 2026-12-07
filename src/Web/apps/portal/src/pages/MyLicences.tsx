import { AegovButton, AegovLink } from '@aegov/designsystem-react'
import { useLocale, useServerList, type RegistryItemSummary, localePath } from '@dsp/shared'
import { BuildingsIcon, EmptyState, IdCardIcon, LinkCard, Loadable, PageContainer, PageHeader, RefreshIcon, Surface, UserIcon, cn, useEnterOnce } from '@dsp/ui'
import { FacetFilter, ListPagination, ListSearch, ListSort, ListStatus } from '../components/ListControls'
import { LoadProblem } from '../components/LoadProblem'
import { accountLists } from '../lib/accountLists'
import { ItemStatusBadge } from '../lib/registry'
import { useLiveList } from '../lib/useLiveList'

/**
 * Licences, registrations and other records held by the citizen or by the entities they represent: search, type and
 * status filters with counts, sorting and pages. Each card says who holds the record.
 */
export default function MyLicences() {
  const { t, l, formatDate } = useLocale()
  const list = useServerList<RegistryItemSummary>((q, signal) => accountLists.records(q, signal), {
    defaults: { sort: ['-issuedAt'], pageSize: 20, facets: ['type', 'status'] },
  })
  const { data: page, error, loading, reload } = list
  const updated = useLiveList(reload, loading)
  const firstLoad = loading && !page
  // Cards enter with the first results only; later searches, filters and pages show at once.
  const enterOnce = useEnterOnce(!firstLoad)
  const items = page?.items ?? []
  const filtered = !!list.query.q || Object.keys(list.query.filters).length > 0
  // Type names come with the rows; facet values are type codes.
  const typeNames = new Map(items.map((i) => [i.typeCode, l(i.typeName)]))
  const statusLabel = (s: string) => t(`registryX.itemStatus.${s}`, { defaultValue: s })
  const typeOptions = (page?.facets?.type ?? []).map((f) => ({ value: f.value, label: typeNames.get(f.value) ?? f.value }))
  const statusOptions = (page?.facets?.status ?? []).map((f) => ({ value: f.value, label: statusLabel(f.value) }))
  const byId = new Map(items.map((i) => [i.id, i]))

  return (
    <PageContainer as="main" id="main-content" className="pt-8 pb-16">
      <PageHeader title={t('account.records')} lead={t('entitiesX.recordsIntro')} />
      {firstLoad && (
        <p role="status" className="sr-only">
          {t('common.loading')}
        </p>
      )}
      <LoadProblem error={error} reload={reload} notFoundTitle={t('registryX.recordsTitle')} backHref="/" backLabel={t('common.goHome')} />

      {page && page.totalCount === 0 && !filtered ? (
        <EmptyState
          icon={<IdCardIcon weight="duotone" className="size-9" />}
          title={t('registryX.recordsEmpty')}
          actions={
            <AegovLink href={localePath('/services')} appearance="solid" variant="primary">
              {t('applications.browse')}
            </AegovLink>
          }
        >
          {t('registryX.recordsEmptyHint')}
        </EmptyState>
      ) : (
        <>
          <div className="mb-6">
            <Surface className="flex flex-col gap-5">
            <div className="flex flex-wrap items-end gap-4">
              <ListSearch list={list} id="records-search" label={t('registryX.searchRecords')} />
              <ListSort
                list={list}
                id="records-sort"
                options={[
                  { value: '-issuedAt', label: t('lists.newestFirst') },
                  { value: 'expiresAt', label: t('certificatesX.sortExpiring') },
                  { value: 'number', label: t('registryX.sortNumber') },
                ]}
              />
            </div>
            {(typeOptions.length > 1 || statusOptions.length > 1) && (
              <div className="grid grid-cols-1 gap-5 lg:grid-cols-2">
                {typeOptions.length > 1 && <FacetFilter list={list} field="type" label={t('registryX.typeFilter')} options={typeOptions} />}
                {statusOptions.length > 1 && <FacetFilter list={list} field="status" label={t('registryX.statusFilter')} options={statusOptions} />}
              </div>
            )}
            </Surface>
          </div>
          <div className="mb-4">
            <ListStatus
              list={list}
              labelFor={(field, value) => (field === 'status' ? statusLabel(value) : field === 'type' ? (typeNames.get(value) ?? value) : value)}
              extra={
                <p className="flex items-center gap-2 text-sm text-aeblack-500">
                  {updated}
                  <AegovButton appearance="link" variant="neutral-max" size="sm" isLoading={loading && !!page} onAegovButtonClick={reload}>
                    <RefreshIcon className="size-4" />
                    {t('common.refresh')}
                  </AegovButton>
                </p>
              }
            />
          </div>
          {page && page.totalCount === 0 && (
            <EmptyState icon={<IdCardIcon weight="duotone" className="size-9" />} title={t('lists.noMatches')}>
              {t('lists.noMatchesHint')}
            </EmptyState>
          )}
          <Loadable loading={firstLoad}>
            <ul className={cn('stagger-children transition-opacity duration-200 grid grid-cols-1 gap-3 md:grid-cols-2', enterOnce, loading && !firstLoad && 'opacity-60')}>
              {items.map((item) => {
                const parent = item.parentItemId ? byId.get(item.parentItemId) : undefined
                const mine = item.holder.kind === 'Person'
                return (
                  <li key={item.id} className="min-w-0">
                    <LinkCard
                      href={localePath(`/licences/${item.id}`)}
                      size="sm"
                      level={2}
                      title={l(item.typeName)}
                      meta={
                        <span className="flex flex-wrap items-center gap-2">
                          <ItemStatusBadge status={item.status} />
                          <span>{item.expiresAt ? t('registryX.expiresOn', { date: formatDate(item.expiresAt) }) : t('registryX.noExpiry')}</span>
                        </span>
                      }
                    >
                      <span className="flex flex-col gap-2 text-sm">
                        <span className="text-aeblack-500 tabular-nums" dir="ltr">
                          {item.number}
                        </span>
                        <span className="flex items-center gap-1.5">
                          {mine ? <UserIcon className="size-4 text-aeblack-500" /> : <BuildingsIcon className="size-4 text-aeblack-500" />}
                          {mine ? t('registryX.heldByMe') : l(item.holder.name)}
                        </span>
                        {(parent || item.parentItemId) && <span>{t('registryX.partOf', { number: parent?.number ?? '' })}</span>}
                      </span>
                    </LinkCard>
                  </li>
                )
              })}
            </ul>
          </Loadable>
          <ListPagination list={list} />
        </>
      )}
    </PageContainer>
  )
}
