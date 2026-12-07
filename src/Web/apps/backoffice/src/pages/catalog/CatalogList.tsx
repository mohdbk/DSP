import { catalogAdminApi, fetchList, useAsync, useLocale, useServerList, type AdminServiceSummary, type ListQuery } from '@/shared'
import { CheckCircleIcon, EyeSlashIcon, GlobeHemisphereEastIcon, MinusCircleIcon, PencilSimpleIcon, PencilSimpleLineIcon, PlusIcon, PowerIcon, SquaresFourIcon, TagIcon } from '@phosphor-icons/react'
import { useCallback, useState } from 'react'
import { Link } from 'react-router'
import { toast } from 'sonner'
import { P } from '@/access/permissions'
import { useAccess } from '@/access/useAccess'
import { ConfirmDialog } from '@/components/app/ConfirmDialog'
import { DataTable, NameCell, type DataColumn, type FilterDef, type RowAction } from '@/components/app/DataTable'
import { Page, PageHeader } from '@/components/app/Page'
import { problemText } from '@/components/app/problem'
import { ToneBadge } from '@/components/app/StatusBadges'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'

/** Contract says topic slug; the API returns { slug, name }. */
function topicOf(s: AdminServiceSummary, l: (v: Record<string, string> | undefined) => string) {
  const tp = s.topic as unknown
  if (typeof tp === 'string') return { slug: tp, label: tp }
  if (tp && typeof tp === 'object') {
    const o = tp as { slug?: string; name?: Record<string, string> }
    return { slug: o.slug ?? '', label: l(o.name) || o.slug || '' }
  }
  return { slug: '', label: '' }
}

export default function CatalogList() {
  const { t, l, formatDate, formatDateTime } = useLocale()
  const { has } = useAccess()
  const [busy, setBusy] = useState<string>()
  const [confirm, setConfirm] = useState<AdminServiceSummary>()
  const canPublish = has(P.catalogPublish)
  const topics = useAsync((signal) => catalogAdminApi.topics(signal), 'admin-topics')
  const fetcher = useCallback((query: ListQuery, signal: AbortSignal) => fetchList<AdminServiceSummary>('/catalog/admin/services', query, signal), [])
  const list = useServerList<AdminServiceSummary>(fetcher, { defaults: { sort: ['name'], facets: ['topic', 'isActive'] } })

  const toggle = async (s: AdminServiceSummary) => {
    setBusy(s.id)
    try {
      await (s.isActive ? catalogAdminApi.deactivate(s.id) : catalogAdminApi.activate(s.id))
      toast.success(t(s.isActive ? 'toast.deactivated' : 'toast.activated', { name: l(s.name) }))
      list.reload()
    } catch (err) {
      toast.error(problemText(err, t('common.errorTitle')))
    } finally {
      setBusy(undefined)
      setConfirm(undefined)
    }
  }

  const topicLabel = (slug: string) => {
    const tp = topics.data?.find((x) => x.slug === slug)
    return tp ? l(tp.name) : slug
  }
  const filters: FilterDef[] = [
    { field: 'topic', label: t('catalog.topic'), kind: 'multiSelect', facet: true, options: topics.data?.map((x) => ({ value: x.slug, label: l(x.name) })), formatValue: topicLabel },
    { field: 'isActive', label: t('catalog.state'), kind: 'select', facet: true, options: [{ value: 'true', label: t('catalog.active') }, { value: 'false', label: t('catalog.inactive') }] },
    { field: 'hasDraft', label: t('studioList.hasDraft'), kind: 'boolean' },
    { field: 'isHidden', label: t('entityReg.hiddenService'), kind: 'boolean' },
  ]
  const columns: DataColumn<AdminServiceSummary>[] = [
    {
      id: 'name',
      header: t('catalog.name'),
      sortable: true,
      className: 'min-w-64 max-w-md whitespace-normal',
      cell: (s) => (
        <NameCell
          to={`/catalog/${s.id}`}
          name={l(s.name)}
          secondary={
            <span dir="ltr" className="font-mono" title={`${s.code} · /${s.slug}`}>
              {s.code}
            </span>
          }
        />
      ),
    },
    { id: 'topic', header: t('catalog.topic'), sortable: true, hideBelow: 'lg', className: 'max-w-48 truncate text-muted-foreground', cell: (s) => topicOf(s, l).label },
    {
      id: 'state',
      header: t('catalog.state'),
      cell: (s) => (
        <div className="flex flex-wrap gap-1">
          <ToneBadge tone={s.isActive ? 'green' : 'slate'} icon={s.isActive ? CheckCircleIcon : MinusCircleIcon} label={s.isActive ? t('catalog.active') : t('catalog.inactive')} />
          {s.publishedVersion ? <ToneBadge tone="techblue" icon={GlobeHemisphereEastIcon} label={t('catalog.published', { v: s.publishedVersion })} /> : <Badge variant="outline">{t('catalog.notPublished')}</Badge>}
          {s.draftVersion && <ToneBadge tone="gold" icon={PencilSimpleLineIcon} label={t('catalog.draft', { v: s.draftVersion })} />}
          {s.isHidden && <ToneBadge tone="slate" icon={EyeSlashIcon} label={t('entityReg.hiddenService')} />}
        </div>
      ),
    },
    {
      id: 'updatedAt',
      header: t('catalog.updated'),
      sortable: true,
      hideBelow: 'md',
      cell: (s) => (
        <span className="text-muted-foreground">
          <span title={formatDateTime(s.updatedAt)} className="tabular-nums">
            {formatDate(s.updatedAt)}
          </span>
          <span className="block max-w-40 truncate text-xs" dir="auto" title={s.updatedBy ?? undefined}>
            {s.updatedBy}
          </span>
        </span>
      ),
    },
  ]
  const rowActions = (s: AdminServiceSummary): RowAction[] => [
    { label: t('catalog.edit'), icon: PencilSimpleIcon, href: `/catalog/${s.id}` },
    ...(canPublish && s.publishedVersion
      ? [{ label: s.isActive ? t('catalog.deactivate') : t('catalog.activate'), icon: PowerIcon, destructive: s.isActive, disabled: busy === s.id, separatorBefore: true, onSelect: () => (s.isActive ? setConfirm(s) : void toggle(s)) }]
      : []),
  ]

  return (
    <Page>
      <PageHeader
        title={t('catalog.title')}
        description={t('catalog.lead')}
        actions={
          <>
            <Button variant="outline" asChild>
              <Link to="/catalog/topics">
                <TagIcon aria-hidden="true" />
                {t('catalog.topicsTitle')}
              </Link>
            </Button>
            {has(P.catalogEdit) && (
              <Button asChild>
                <Link to="/catalog/new">
                  <PlusIcon aria-hidden="true" />
                  {t('catalog.newService')}
                </Link>
              </Button>
            )}
          </>
        }
      />
      <DataTable
        id="catalogue"
        list={list}
        caption={t('catalog.title')}
        searchLabel={t('catalog.filter')}
        columns={columns}
        rowKey={(s) => s.id}
        filters={filters}
        rowActions={rowActions}
        empty={{ icon: SquaresFourIcon, title: t('catalog.empty') }}
      />
      <ConfirmDialog
        open={!!confirm}
        onOpenChange={(o) => !o && setConfirm(undefined)}
        title={t('catalog.deactivate')}
        description={t('catalog.deactivateConfirm', { name: confirm ? l(confirm.name) : '' })}
        confirmLabel={t('catalog.deactivate')}
        destructive
        busy={!!confirm && busy === confirm.id}
        onConfirm={() => confirm && void toggle(confirm)}
      />
    </Page>
  )
}
