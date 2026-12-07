import { useLocale, useServerList, type ListQuery } from '@/shared'
import { BuildingsIcon } from '@phosphor-icons/react'
import { useCallback } from 'react'
import { DataTable, NameCell, type DataColumn, type FilterDef } from '@/components/app/DataTable'
import { Page, PageHeader } from '@/components/app/Page'
import { useLabels } from '@/components/app/useLabels'
import { ENTITY_STATUSES, registryAdminApi, type EntitySummary } from './api'
import { EntityStatusBadge } from './parts'

/** Entities registered by citizens (organisations, establishments…): search by name, identifier or verification reference; filter by type, status and registration date. */
export default function EntitiesList() {
  const { t, l, formatDateTime } = useLocale()
  const fetcher = useCallback((query: ListQuery, signal: AbortSignal) => registryAdminApi.entities(query, signal), [])
  const list = useServerList<EntitySummary>(fetcher, { defaults: { sort: ['-updatedAt'], facets: ['type', 'status'] } })
  const typeCodes = [...(list.data?.facets?.type?.map((f) => f.value) ?? []), ...(list.data?.items.map((e) => e.typeCode) ?? [])]
  const typeName = useLabels(registryAdminApi.entityTypesPage, typeCodes, (x) => x.code, (x) => l(x.name))

  const filters: FilterDef[] = [
    { field: 'type', label: t('entities.type'), kind: 'multiSelect', facet: true, formatValue: typeName },
    { field: 'status', label: t('registry.status'), kind: 'multiSelect', facet: true, options: ENTITY_STATUSES.map((s) => ({ value: s, label: t(`registry.orgStatus.${s}`) })) },
    { field: 'createdAt', label: t('entities2.registered'), kind: 'dateRange' },
  ]
  const columns: DataColumn<EntitySummary>[] = [
    {
      id: 'identityKey',
      header: t('entities.name'),
      sortable: true,
      cell: (e) => <NameCell to={`/registry/entities/${e.id}`} name={l(e.name) || Object.values(e.identifiers).join(' · ')} />,
      className: 'max-w-72 whitespace-normal',
    },
    { id: 'type', header: t('entities.type'), sortable: true, cell: (e) => l(e.typeName) || typeName(e.typeCode) },
    {
      id: 'identifiers',
      header: t('entities.identifiers'),
      hideBelow: 'lg',
      cell: (e) => (
        <span dir="ltr" className="font-mono text-xs">
          {Object.values(e.identifiers).join(' · ')}
        </span>
      ),
    },
    { id: 'status', header: t('registry.status'), sortable: true, cell: (e) => <EntityStatusBadge status={e.status} /> },
    { id: 'updatedAt', header: t('registry.updated'), sortable: true, hideBelow: 'md', cell: (e) => <span className="text-muted-foreground tabular-nums">{formatDateTime(e.updatedAt)}</span> },
  ]
  return (
    <Page>
      <PageHeader title={t('entities.title')} description={t('entities.lead')} />
      <DataTable
        id="entities"
        list={list}
        caption={t('entities.title')}
        searchLabel={t('entities.searchPlaceholder')}
        columns={columns}
        rowKey={(e) => e.id}
        filters={filters}
        empty={{ icon: BuildingsIcon, title: t('entities.empty') }}
      />
    </Page>
  )
}
