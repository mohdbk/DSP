import { APPLICATION_STATUSES, fetchList, formatEmiratesId, useLocale, useServerList, type AdminServiceSummary, type BackofficeApplicationSummary, type ListQuery, type ServerList } from '@/shared'
import { FadersHorizontalIcon, FilesIcon, PlusIcon, TrashIcon } from '@phosphor-icons/react'
import { useCallback, useState } from 'react'
import { DataTable, NameCell, type DataColumn, type FilterDef } from '@/components/app/DataTable'
import { Page, PageHeader } from '@/components/app/Page'
import { useLabels } from '@/components/app/useLabels'
import { PaymentStatusBadge, StatusBadge } from '@/components/app/StatusBadges'
import { TextInput } from '@/components/fields'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Popover, PopoverContent, PopoverTrigger } from '@/components/ui/popover'

interface FieldFilter {
  path: string
  value: string
}

/** Form-field filters live in the list query as f.data.<path>=<value> (the server matches the JSON path). */
const dataFilters = (query: ListQuery): FieldFilter[] =>
  Object.entries(query.filters)
    .filter(([k, v]) => k.startsWith('data.') && v.length > 0)
    .map(([k, v]) => ({ path: k.slice(5), value: v[0] }))

/** Filters on values inside the application data, e.g. a student number. */
function DataFieldFilters({ query, setQuery }: { query: ListQuery; setQuery: ServerList<unknown>['setQuery'] }) {
  const { t, formatNumber } = useLocale()
  const active = dataFilters(query)
  const [draft, setDraft] = useState<FieldFilter[]>(active.length ? active : [{ path: '', value: '' }])
  const apply = () => {
    const filters = Object.fromEntries(Object.entries(query.filters).filter(([k]) => !k.startsWith('data.')))
    for (const f of draft) if (f.path.trim() && f.value.trim()) filters[`data.${f.path.trim()}`] = [f.value.trim()]
    setQuery({ filters })
  }
  const set = (i: number, patch: Partial<FieldFilter>) => setDraft((d) => d.map((f, j) => (j === i ? { ...f, ...patch } : f)))
  return (
    <Popover>
      <PopoverTrigger asChild>
        <Button variant="outline" size="sm" className={active.length ? 'h-8' : 'h-8 border-dashed'}>
          <FadersHorizontalIcon aria-hidden="true" />
          {t('apps.fieldFilters')}
          {active.length > 0 && (
            <Badge variant="secondary" className="rounded-sm px-1 font-normal">
              {formatNumber(active.length)}
            </Badge>
          )}
        </Button>
      </PopoverTrigger>
      <PopoverContent className="w-96 space-y-3" align="start">
        <p className="text-xs text-muted-foreground">{t('apps.fieldFiltersHint')}</p>
        <form
          className="flex flex-col gap-3"
          onSubmit={(e) => {
            e.preventDefault()
            apply()
          }}
        >
          {draft.map((f, i) => (
            <div key={i} className="flex items-end gap-2">
              <TextInput id={`ff-path-${i}`} className="flex-1" label={t('apps.fieldPath')} value={f.path} onChange={(v) => set(i, { path: v })} dir="ltr" placeholder="student/fullName" />
              <TextInput id={`ff-value-${i}`} className="flex-1" label={t('apps.fieldValue')} value={f.value} onChange={(v) => set(i, { value: v })} />
              <Button type="button" variant="ghost" size="icon" aria-label={t('common.remove')} onClick={() => setDraft((d) => (d.length > 1 ? d.filter((_, j) => j !== i) : [{ path: '', value: '' }]))}>
                <TrashIcon aria-hidden="true" />
              </Button>
            </div>
          ))}
          <div className="flex flex-wrap justify-between gap-2">
            <Button type="button" variant="ghost" size="sm" onClick={() => setDraft((d) => [...d, { path: '', value: '' }])}>
              <PlusIcon aria-hidden="true" />
              {t('apps.addFilter')}
            </Button>
            <Button type="submit" size="sm">
              {t('apps.apply')}
            </Button>
          </div>
        </form>
      </PopoverContent>
    </Popover>
  )
}

/** Applications: free text (also matches data values), status, service, payment, submission date and data-field filters. */
export default function ApplicationsSearch() {
  const { t, l, formatDateTime } = useLocale()
  const fetcher = useCallback((query: ListQuery, signal: AbortSignal) => fetchList<BackofficeApplicationSummary>('/backoffice/applications', query, signal), [])
  const list = useServerList<BackofficeApplicationSummary>(fetcher, { defaults: { sort: ['-submittedAt'], facets: ['status', 'paymentStatus', 'serviceId'] } })
  const servicesFetcher = useCallback((query: ListQuery, signal: AbortSignal) => fetchList<AdminServiceSummary>('/catalog/admin/services', query, signal), [])
  const serviceIds = list.data?.facets?.serviceId?.map((f) => f.value) ?? []
  const serviceLabel = useLabels(servicesFetcher, serviceIds, (x) => x.id, (x) => l(x.name), 'id')

  const filters: FilterDef[] = [
    { field: 'status', label: t('apps.status'), kind: 'multiSelect', facet: true, options: APPLICATION_STATUSES.map((s) => ({ value: s, label: t(`status.${s}`) })) },
    { field: 'serviceId', label: t('apps.service'), kind: 'multiSelect', facet: true, formatValue: serviceLabel },
    { field: 'applicantType', label: t('apps3.applicantType'), kind: 'select', options: [{ value: 'person', label: t('apps3.person') }, { value: 'organization', label: t('apps3.organization') }] },
    {
      field: 'paymentStatus',
      label: t('apps.payment'),
      kind: 'multiSelect',
      facet: true,
      options: (['NotRequired', 'Pending', 'Paid', 'Failed'] as const).map((s) => ({ value: s, label: t(`paymentStatus.${s}`, { defaultValue: s }) })),
    },
    { field: 'submittedAt', label: t('apps.submitted'), kind: 'dateRange' },
  ]

  const columns: DataColumn<BackofficeApplicationSummary>[] = [
    {
      id: 'referenceNumber',
      header: t('apps.reference'),
      sortable: true,
      cell: (a) => (
        <NameCell
          to={`/applications/${a.id}`}
          name={
            <span dir="ltr" className="font-mono text-xs">
              {a.referenceNumber}
            </span>
          }
        />
      ),
    },
    { id: 'serviceName', header: t('apps.service'), sortable: true, className: 'max-w-64 whitespace-normal', cell: (a) => l(a.serviceName) },
    {
      id: 'applicantName',
      header: t('apps.applicant'),
      sortable: true,
      cell: (a) => {
        const name = a.applicant?.name ?? a.applicantName
        const eid = a.applicant?.emiratesId ?? a.applicantEmiratesId
        return (
          <>
            <span className="block">{name ? l(name) : t('common.noValue')}</span>
            {eid && (
              <span className="block text-xs text-muted-foreground" dir="ltr">
                {formatEmiratesId(eid)}
              </span>
            )}
          </>
        )
      },
    },
    { id: 'status', header: t('apps.status'), sortable: true, cell: (a) => <StatusBadge status={a.status} name={a.statusName} /> },
    { id: 'paymentStatus', header: t('apps.payment'), hideBelow: 'lg', cell: (a) => <PaymentStatusBadge status={a.paymentStatus} /> },
    { id: 'submittedAt', header: t('apps.submitted'), sortable: true, hideBelow: 'md', cell: (a) => <span className="text-muted-foreground tabular-nums">{formatDateTime(a.submittedAt)}</span> },
  ]

  return (
    <Page>
      <PageHeader title={t('apps.title')} description={t('apps.lead')} />
      <DataTable
        id="applications"
        list={list}
        caption={t('apps.title')}
        searchLabel={t('apps.searchPlaceholder')}
        columns={columns}
        rowKey={(a) => a.id}
        filters={filters}
        toolbarEnd={<DataFieldFilters key={JSON.stringify(dataFilters(list.query))} query={list.query} setQuery={list.setQuery} />}
        empty={{ icon: FilesIcon, title: t('apps.empty'), description: t('apps.emptyHint') }}
      />
    </Page>
  )
}
