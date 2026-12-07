import { useLocale, useServerList, type ListQuery } from '@/shared'
import { CertificateIcon } from '@phosphor-icons/react'
import { useCallback } from 'react'
import { DataTable, NameCell, type DataColumn, type FilterDef } from '@/components/app/DataTable'
import { Page, PageHeader } from '@/components/app/Page'
import { useLabels } from '@/components/app/useLabels'
import { ITEM_STATUSES, registryAdminApi, type RegistryItemSummary } from './api'
import { HolderCell, ItemStatusBadge } from './parts'

/** Records (licences, branches, certificates…): search by number or holder; filter by type, status, issue and expiry dates. */
export default function ItemsList() {
  const { t, l, formatDate, formatDateTime } = useLocale()
  const fetcher = useCallback((query: ListQuery, signal: AbortSignal) => registryAdminApi.items(query, signal), [])
  const list = useServerList<RegistryItemSummary>(fetcher, { defaults: { sort: ['-issuedAt'], facets: ['type', 'status'] } })
  const typeCodes = [...(list.data?.facets?.type?.map((f) => f.value) ?? []), ...(list.data?.items.map((x) => x.typeCode) ?? [])]
  const typeName = useLabels(registryAdminApi.itemTypesPage, typeCodes, (x) => x.code, (x) => l(x.name))

  const filters: FilterDef[] = [
    { field: 'type', label: t('registry.itemType'), kind: 'multiSelect', facet: true, formatValue: typeName },
    { field: 'status', label: t('registry.status'), kind: 'multiSelect', facet: true, options: ITEM_STATUSES.map((s) => ({ value: s, label: t(`registry.itemStatus.${s}`) })) },
    { field: 'issuedAt', label: t('registry.issued'), kind: 'dateRange' },
    { field: 'expiresAt', label: t('registry.expires'), kind: 'dateRange' },
  ]
  const columns: DataColumn<RegistryItemSummary>[] = [
    {
      id: 'number',
      header: t('registry.itemNumber'),
      sortable: true,
      cell: (x) => (
        <NameCell
          to={`/registry/items/${x.id}`}
          name={
            <span dir="ltr" className="font-mono text-xs">
              {x.number}
            </span>
          }
        />
      ),
    },
    { id: 'type', header: t('registry.itemType'), sortable: true, cell: (x) => l(x.typeName) || typeName(x.typeCode) },
    { id: 'holder', header: t('registry.holder'), cell: (x) => <HolderCell holder={x.holder} />, className: 'max-w-64' },
    { id: 'status', header: t('registry.status'), sortable: true, cell: (x) => <ItemStatusBadge status={x.status} /> },
    { id: 'issuedAt', header: t('registry.issued'), sortable: true, hideBelow: 'lg', cell: (x) => <span className="text-muted-foreground tabular-nums" title={formatDateTime(x.issuedAt)}>{formatDate(x.issuedAt)}</span> },
    {
      id: 'expiresAt',
      header: t('registry.expires'),
      sortable: true,
      hideBelow: 'md',
      cell: (x) => <span className="text-muted-foreground tabular-nums">{x.expiresAt ? formatDate(x.expiresAt) : t('registry.noExpiry')}</span>,
    },
  ]
  return (
    <Page>
      <PageHeader title={t('registry.recordsTitle')} description={t('registry.recordsLead')} />
      <DataTable
        id="records"
        list={list}
        caption={t('registry.recordsTitle')}
        searchLabel={t('registry.itemsSearchPlaceholder')}
        columns={columns}
        rowKey={(x) => x.id}
        filters={filters}
        empty={{ icon: CertificateIcon, title: t('registry2.noRecords') }}
      />
    </Page>
  )
}
