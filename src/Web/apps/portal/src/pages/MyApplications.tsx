import { AegovBadge, AegovButton, AegovLink } from '@aegov/designsystem-react'
import { StatusBadge, getClaim, maskEmiratesId, useAsync, useLocale, useServerList, type ApplicationSummary, localePath } from '@dsp/shared'
import { BuildingsIcon, CoinsIcon, DataTable, EditIcon, EmptyState, IconTile, IdCardIcon, LinkCard, Loadable, PageContainer, PageHeader, Panel, PlusIcon, RefreshIcon, Surface, TBody, THead, Td, Th, Tr, TrayIcon, WarningIcon, cn, useEnterOnce } from '@dsp/ui'
import { useMemo } from 'react'
import { useAuth } from 'react-oidc-context'
import { FacetFilter, ListPagination, ListSearch, ListSort, ListStatus } from '../components/ListControls'
import { LoadProblem } from '../components/LoadProblem'
import { placeholderApplications } from '../lib/accountPlaceholders'
import { listApplications, listNeedsAction } from '../lib/applicationLists'
import { useLiveList } from '../lib/useLiveList'

export default function MyApplications() {
  const { t, l, formatDateTime, money } = useLocale()
  const auth = useAuth()
  const emiratesId = maskEmiratesId(getClaim(auth.user, 'EmiratesId', 'emirates_id'))
  const list = useServerList<ApplicationSummary>((q, signal) => listApplications(q, signal), {
    defaults: { sort: ['-submittedAt'], pageSize: 20, facets: ['status', 'paymentStatus'] },
  })
  // What needs the citizen now, whatever the list's filters: a separate, small query.
  const actions = useAsync((signal) => listNeedsAction(signal), `apps-action:${list.data?.totalCount ?? ''}`)
  const updated = useLiveList(list.reload, list.loading)

  // First load: cards and table drawn from generated placeholders as auto skeletons (personal data is never remembered).
  const firstLoad = list.loading && !list.data
  // Cards enter with the first results only; later searches, filters and pages show at once.
  const enterOnce = useEnterOnce(!firstLoad)
  const placeholders = useMemo(() => placeholderApplications(4), [])
  const rows = firstLoad ? placeholders : (list.data?.items ?? [])
  const pending = actions.data?.items ?? []
  const filtered = !!list.query.q || Object.keys(list.query.filters).length > 0
  const nothingAtAll = !!list.data && list.data.totalCount === 0 && !filtered
  const statusOptions = (list.data?.facets?.status ?? []).map((f) => ({ value: f.value, label: t(`status.${f.value}`, { defaultValue: f.value }) }))

  return (
    <PageContainer as="main" id="main-content" className="pt-8 pb-16">
      <PageHeader
        title={t('applications.title')}
        lead={
          <>
            {t('applications.intro')}
            {emiratesId && (
              <span className="mt-2 flex items-center gap-2 text-sm text-aeblack-500">
                <IdCardIcon className="size-4" />
                <span dir="ltr">{t('applications.emiratesId', { id: emiratesId })}</span>
              </span>
            )}
          </>
        }
        actions={
          !nothingAtAll &&
          !firstLoad && (
            <AegovLink href={localePath('/services')} appearance="solid" variant="primary">
              <PlusIcon className="size-5" />
              {t('applications.newApplication')}
            </AegovLink>
          )
        }
      />
      {firstLoad && (
        <p role="status" className="sr-only">
          {t('common.loading')}
        </p>
      )}
      <LoadProblem error={list.error} reload={list.reload} notFoundTitle={t('applications.title')} backHref="/" backLabel={t('common.goHome')} />

      {pending.length > 0 && (
        <Panel
          id="action-required"
          icon={WarningIcon}
          className="mb-8"
          title={
            <>
              {t('applications.actionRequired')}
              <AegovBadge variant="aegold">{actions.data?.totalCount ?? pending.length}</AegovBadge>
            </>
          }
        >
          <ul className="flex flex-col divide-y divide-aeblack-100">
            {pending.map((a) => {
              const pay = a.actionRequired?.type === 'Pay'
              const Icon = pay ? CoinsIcon : EditIcon
              return (
                <li key={a.id} className="flex min-w-0 flex-wrap items-center gap-4 py-4 first:pt-0 last:pb-0">
                  <IconTile icon={Icon} />
                  <div className="min-w-0 flex-1">
                    <p className="font-semibold text-aeblack-800">{l(a.serviceName)}</p>
                    <p className="text-sm whitespace-nowrap text-aeblack-500 tabular-nums">
                      <span dir="ltr">{a.referenceNumber}</span>
                    </p>
                    {a.actionRequired?.note && <p className="mt-1 text-sm text-aeblack-600">{a.actionRequired.note}</p>}
                  </div>
                  <div className="w-full sm:w-auto">
                    {pay ? (
                      <AegovLink href={localePath(`/applications/${a.id}#owed-action`)} appearance="soft" variant="primary" size="sm">
                        {t('applications.pay')} {a.amountDue ? money(a.amountDue, a.currency) : ''}
                      </AegovLink>
                    ) : (
                      <AegovLink href={localePath(`/applications/${a.id}/correct`)} appearance="outline" variant="primary" size="sm">
                        {t('applications.correct')}
                      </AegovLink>
                    )}
                  </div>
                </li>
              )
            })}
          </ul>
        </Panel>
      )}

      {nothingAtAll ? (
        <EmptyState
          icon={<TrayIcon weight="duotone" className="size-9" />}
          title={t('applications.empty')}
          actions={
            <AegovLink href={localePath('/services')} appearance="solid" variant="primary">
              {t('applications.browse')}
            </AegovLink>
          }
        >
          {t('applications.emptyHint')}
        </EmptyState>
      ) : (
        <>
          <div className="mb-6">
            <Surface className="flex flex-col gap-5">
            <div className="flex flex-wrap items-end gap-4">
              <ListSearch list={list} id="applications-search" label={t('applications.search')} />
              <ListSort
                list={list}
                id="applications-sort"
                options={[
                  { value: '-submittedAt', label: t('lists.newestFirst') },
                  { value: 'submittedAt', label: t('lists.oldestFirst') },
                  { value: '-updatedAt', label: t('lists.recentlyUpdated') },
                ]}
              />
            </div>
            {statusOptions.length > 1 && <FacetFilter list={list} field="status" label={t('applications.status')} options={statusOptions} />}
            </Surface>
          </div>
          <div className="mb-4">
            <ListStatus
              list={list}
              labelFor={(field, value) => (field === 'status' ? t(`status.${value}`, { defaultValue: value }) : value)}
              extra={
                <p className="flex items-center gap-2 text-sm text-aeblack-500">
                  {updated}
                  <AegovButton appearance="link" variant="neutral-max" size="sm" isLoading={list.loading && !!list.data} onAegovButtonClick={list.reload}>
                    <RefreshIcon className="size-4" />
                    {t('common.refresh')}
                  </AegovButton>
                </p>
              }
            />
          </div>

          {list.data && list.data.totalCount === 0 && filtered && (
            <EmptyState icon={<TrayIcon weight="duotone" className="size-9" />} title={t('lists.noMatches')}>
              {t('lists.noMatchesHint')}
            </EmptyState>
          )}

          {rows.length > 0 && (
            <Loadable loading={firstLoad}>
              {/* Phones: cards */}
              <ul className={cn('stagger-children transition-opacity duration-200 flex flex-col gap-3 md:hidden', enterOnce, list.loading && !firstLoad && 'opacity-60')} aria-label={t('applications.title')}>
                {rows.map((a) => (
                  <li key={a.id}>
                    <LinkCard
                      href={localePath(`/applications/${a.id}`)}
                      size="sm"
                      level={2}
                      title={l(a.serviceName)}
                      badge={
                        <span className="flex flex-wrap items-center gap-2">
                          <StatusBadge status={a.status} name={a.statusName} />
                          {a.actionRequired && <AegovBadge variant="aegold">{a.actionRequired.type === 'Pay' ? t('applications.pay') : t('applications.correct')}</AegovBadge>}
                        </span>
                      }
                      meta={
                        <>
                          {t('applications.submitted')}: {formatDateTime(a.submittedAt)}
                        </>
                      }
                    >
                      {a.onBehalfOf && (
                        <span className="flex items-center gap-1.5 text-sm">
                          <BuildingsIcon className="size-4" />
                          {t('registryX.onBehalfOf', { name: l(a.onBehalfOf) })}
                        </span>
                      )}
                      <span className="block text-sm text-aeblack-500 tabular-nums" dir="ltr">
                        {a.referenceNumber}
                      </span>
                    </LinkCard>
                  </li>
                ))}
              </ul>

              {/* Tablet and up: table */}
              <div className={cn('hidden transition-opacity duration-200 md:block', list.loading && !firstLoad && 'opacity-60')}>
                <DataTable caption={t('applications.title')} minWidth="sm">
                  <THead>
                    <Th>{t('applications.reference')}</Th>
                    <Th>{t('applications.service')}</Th>
                    <Th>{t('applications.status')}</Th>
                    <Th>{t('applications.submitted')}</Th>
                    <Th>{t('applications.action')}</Th>
                  </THead>
                  <TBody>
                    {rows.map((a) => (
                      <Tr key={a.id}>
                        <Th scope="row" className="font-normal">
                          <AegovLink href={localePath(`/applications/${a.id}`)}>
                            <span dir="ltr">{a.referenceNumber}</span>
                          </AegovLink>
                        </Th>
                        <Td>
                          {l(a.serviceName)}
                          {a.onBehalfOf && (
                            <span className="mt-0.5 flex items-center gap-1.5 text-sm text-aeblack-500">
                              <BuildingsIcon className="size-4" />
                              {t('registryX.onBehalfOf', { name: l(a.onBehalfOf) })}
                            </span>
                          )}
                        </Td>
                        <Td>
                          <StatusBadge status={a.status} name={a.statusName} />
                        </Td>
                        <Td className="whitespace-nowrap text-aeblack-600">{formatDateTime(a.submittedAt)}</Td>
                        <Td>
                          {a.actionRequired ? (
                            <AegovLink href={localePath(a.actionRequired.type === 'Pay' ? `/applications/${a.id}#owed-action` : `/applications/${a.id}/correct`)} appearance="soft" variant="primary" size="sm">
                              {a.actionRequired.type === 'Pay' ? <CoinsIcon className="size-4" /> : <EditIcon className="size-4" />}
                              {a.actionRequired.type === 'Pay' ? t('applications.pay') : t('applications.correct')}
                            </AegovLink>
                          ) : (
                            <span className="text-aeblack-500">{t('common.noValue')}</span>
                          )}
                        </Td>
                      </Tr>
                    ))}
                  </TBody>
                </DataTable>
              </div>
            </Loadable>
          )}
          <ListPagination list={list} />
        </>
      )}
    </PageContainer>
  )
}
