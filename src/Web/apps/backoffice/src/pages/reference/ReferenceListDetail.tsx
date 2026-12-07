import { fetchList, useAsync, useLocale, useServerList, type L, type ListQuery } from '@/shared'
import { ListBulletsIcon, MagnifyingGlassIcon, PauseCircleIcon, PencilSimpleIcon, PlayCircleIcon, PlusIcon, TrashIcon } from '@phosphor-icons/react'
import { useCallback, useRef, useState } from 'react'
import { useParams } from 'react-router'
import { toast } from 'sonner'
import { DataTable } from '@/components/app/DataTable'
import { DetailSkeleton, Page, PageHeader } from '@/components/app/Page'
import { ToneBadge } from '@/components/app/StatusBadges'
import { ProblemAlert } from '@/components/app/ProblemAlert'
import { Spinner } from '@/components/app/Spinner'
import { LField, TextInput } from '@/components/fields'
import { ServerCombobox } from '@/components/app/ServerCombobox'
import { useEmptyL } from '@/components/useEmptyL'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { useCrumbLabel } from '@/layout/crumbs-context'
import { referenceAdminApi, type ReferenceItem, type ReferenceList } from './api'

const ITEM_CODE = /^[a-z0-9]+([-_.][a-z0-9]+)*$/

interface ItemDraft {
  isNew: boolean
  code: string
  labels: L
  order: string
  parentCode: string
  externalCodes: Array<{ system: string; value: string }>
}

/** One reference list: its items (add, relabel, reorder, deactivate — never delete), external codes and settings. */
export default function ReferenceListDetail() {
  const { code = '' } = useParams()
  const { t, l, lang, formatDateTime } = useLocale()
  const emptyL = useEmptyL()
  const { data, error, loading, reload } = useAsync((signal) => referenceAdminApi.list(code, signal), `reference-list:${code}`)
  const [updated, setUpdated] = useState<ReferenceList>()
  const list = updated?.code === code ? updated : data
  const parent = useAsync((signal) => (list?.parentListCode ? referenceAdminApi.list(list.parentListCode, signal) : Promise.resolve(undefined)), `reference-list-parent:${list?.parentListCode ?? '-'}`)
  useCrumbLabel(list ? l(list.name) || list.code : undefined)
  // Items are a server-side list of their own (/items), like every listing.
  const listRef = useRef(list)
  listRef.current = list
  const itemsFetcher = useCallback(
    (query: ListQuery, signal: AbortSignal) => fetchList<ReferenceItem>(`/reference/admin/lists/${encodeURIComponent(code)}/items`, query, signal),
    [code],
  )
  const parentItemsFetcher = useCallback(
    (query: ListQuery, signal: AbortSignal) =>
      fetchList<ReferenceItem>(`/reference/admin/lists/${encodeURIComponent(listRef.current?.parentListCode ?? '')}/items`, query, signal),
    // eslint-disable-next-line react-hooks/exhaustive-deps -- refetch once the parent list is known
    [list?.parentListCode],
  )
  const items = useServerList<ReferenceItem>(itemsFetcher, { key: `${code}|${list?.updatedAt ?? ''}`, defaults: { sort: ['order'] } })

  const [item, setItem] = useState<ItemDraft>()
  const [settings, setSettings] = useState<{ name: L; description: L; parentListCode: string }>()
  const [busy, setBusy] = useState(false)
  const [actionError, setActionError] = useState<unknown>()
  const [submitted, setSubmitted] = useState(false)
  const [lookup, setLookup] = useState({ system: 'outsystems', value: '' })
  const [lookupResult, setLookupResult] = useState<{ item?: ReferenceItem; missing?: boolean }>()

  const parentLabel = (c?: string | null) => (c ? l(parent.data?.items.find((x) => x.code === c)?.labels ?? {}) || c : t('common.noValue'))

  const run = async (action: () => Promise<ReferenceList>, done?: () => void) => {
    setBusy(true)
    setActionError(undefined)
    try {
      setUpdated(await action())
      toast.success(t('toast.saved'))
      done?.()
      items.reload()
    } catch (err) {
      setActionError(err)
    } finally {
      setBusy(false)
    }
  }

  const openItem = (existing?: ReferenceItem) => {
    setSubmitted(false)
    setActionError(undefined)
    const nextOrder = Math.max(0, ...(list?.items.map((x) => x.order) ?? [0])) + 10
    setItem(
      existing
        ? { isNew: false, code: existing.code, labels: existing.labels, order: String(existing.order), parentCode: existing.parentCode ?? '', externalCodes: Object.entries(existing.externalCodes).map(([system, value]) => ({ system, value })) }
        : { isNew: true, code: '', labels: emptyL(), order: String(nextOrder), parentCode: '', externalCodes: [] },
    )
  }

  const saveItem = () => {
    if (!item) return
    setSubmitted(true)
    if (!ITEM_CODE.test(item.code) || Object.values(item.labels).every((v) => !v.trim())) return
    void run(
      () => referenceAdminApi.saveItem(code, item.code, {
        labels: item.labels,
        order: Number.parseInt(item.order, 10) || 0,
        parentCode: item.parentCode || null,
        externalCodes: Object.fromEntries(item.externalCodes.filter((e) => e.system.trim() && e.value.trim()).map((e) => [e.system.trim(), e.value.trim()])),
      }),
      () => setItem(undefined),
    )
  }

  const findExternal = async () => {
    setLookupResult(undefined)
    try {
      setLookupResult({ item: await referenceAdminApi.map(code, lookup.system.trim(), lookup.value.trim()) })
    } catch {
      setLookupResult({ missing: true })
    }
  }

  return (
    <Page>
      <PageHeader
        title={list ? l(list.name) || list.code : t('refData.title')}
        description={list ? (list.description ? l(list.description) : t('refData.listLead', { code: list.code })) : undefined}
        actions={
          list && (
            <div className="flex flex-wrap gap-2">
              <Button variant="outline" onClick={() => { setActionError(undefined); setSettings({ name: list.name, description: list.description ?? emptyL(), parentListCode: list.parentListCode ?? '' }) }}>
                <PencilSimpleIcon aria-hidden="true" />
                {t('refData.editList')}
              </Button>
              <Button onClick={() => openItem()}>
                <PlusIcon aria-hidden="true" />
                {t('refData.addItem')}
              </Button>
            </div>
          )
        }
      />
      <ProblemAlert error={error} actions={<Button variant="outline" onClick={reload}>{t('common.retry')}</Button>} />
      <ProblemAlert error={!item && !settings ? actionError : undefined} />
      {loading && !list && <DetailSkeleton />}
      {list && (
        <>
          <DataTable
            id="reference-items"
            list={items}
            caption={t('refData.items')}
            columns={[
              {
                id: 'code',
                header: t('refData.itemLabel'),
                sortable: true,
                cell: (x: ReferenceItem) => (
                  <div className={x.isActive ? 'min-w-0' : 'min-w-0 text-muted-foreground'}>
                    <Button variant="link" className="h-auto p-0 font-medium text-inherit" onClick={() => openItem(x)}>
                      {l(x.labels) || x.code}
                    </Button>
                    <span dir="ltr" className="block font-mono text-xs text-muted-foreground">
                      {x.code}
                    </span>
                  </div>
                ),
              },
              { id: 'labels', header: t('refData2.otherLanguage'), hideBelow: 'lg', cell: (x: ReferenceItem) => <span dir="auto" className="text-muted-foreground">{lang === 'ar' ? x.labels.en : x.labels.ar}</span> },
              { id: 'order', header: t('refData.order'), sortable: true, numeric: true, cell: (x: ReferenceItem) => x.order },
              ...(list.parentListCode ? [{ id: 'parentCode', header: t('refData.parentItem'), sortable: true, cell: (x: ReferenceItem) => parentLabel(x.parentCode) }] : []),
              {
                id: 'externalCodes',
                header: t('refData.externalCodes'),
                hideBelow: 'xl',
                cell: (x: ReferenceItem) =>
                  Object.entries(x.externalCodes).length === 0 ? (
                    <span className="text-muted-foreground">{t('common.noValue')}</span>
                  ) : (
                    <span className="text-xs">
                      {Object.entries(x.externalCodes).map(([sys, v]) => (
                        <span key={sys} dir="ltr" className="block">
                          <span className="text-muted-foreground">{sys}:</span> <span className="font-mono">{v}</span>
                        </span>
                      ))}
                    </span>
                  ),
              },
              { id: 'isActive', header: t('refData.status'), cell: (x: ReferenceItem) => <ToneBadge tone={x.isActive ? 'green' : 'slate'} label={x.isActive ? t('refData.active') : t('refData.inactive')} /> },
            ]}
            rowKey={(x) => x.code}
            filters={[{ field: 'isActive', label: t('refData.status'), kind: 'select', options: [{ value: 'true', label: t('refData.active') }, { value: 'false', label: t('refData.inactive') }] }]}
            rowActions={(x) => [
              { label: t('refData.editItem', { code: x.code }), icon: PencilSimpleIcon, onSelect: () => openItem(x) },
              {
                label: x.isActive ? t('refData.deactivate') : t('refData.activate'),
                icon: x.isActive ? PauseCircleIcon : PlayCircleIcon,
                disabled: busy,
                separatorBefore: true,
                onSelect: () => void run(() => referenceAdminApi.setItemActive(code, x.code, !x.isActive)),
              },
            ]}
            empty={{ icon: ListBulletsIcon, title: t('refData.noItems'), description: t('refData.neverDelete') }}
          />

          <section className="rounded-lg border p-4" aria-labelledby="ref-lookup-title">
            <h2 id="ref-lookup-title" className="mb-1 font-semibold">{t('refData.findTitle')}</h2>
            <p className="mb-3 text-sm text-muted-foreground">{t('refData.findLead')}</p>
            <div className="flex flex-wrap items-end gap-3">
              <TextInput id="ref-find-system" label={t('refData.externalSystem')} dir="ltr" value={lookup.system} onChange={(system) => setLookup({ ...lookup, system })} className="w-48" />
              <TextInput id="ref-find-value" label={t('refData.externalValue')} dir="ltr" value={lookup.value} onChange={(value) => setLookup({ ...lookup, value })} className="w-72" />
              <Button variant="outline" disabled={!lookup.system.trim() || !lookup.value.trim()} onClick={() => void findExternal()}>
                <MagnifyingGlassIcon aria-hidden="true" />
                {t('refData.find')}
              </Button>
            </div>
            {lookupResult?.item && (
              <p className="mt-3 text-sm" role="status">
                {t('refData.foundItem', { code: lookupResult.item.code, label: l(lookupResult.item.labels) })}
              </p>
            )}
            {lookupResult?.missing && <p className="mt-3 text-sm text-muted-foreground" role="status">{t('refData.notMapped')}</p>}
          </section>
          <p className="text-xs text-muted-foreground">{t('refData.lastChange', { when: formatDateTime(list.updatedAt), who: list.updatedBy })}</p>
        </>
      )}

      <Dialog open={!!item} onOpenChange={(open) => !open && setItem(undefined)}>
        <DialogContent className="sm:max-w-xl">
          <DialogHeader>
            <DialogTitle>{item?.isNew ? t('refData.addItem') : t('refData.editItem', { code: item?.code ?? '' })}</DialogTitle>
            <DialogDescription>{t('refData.itemLead')}</DialogDescription>
          </DialogHeader>
          {item && (
            <div className="flex max-h-[65vh] flex-col gap-4 overflow-y-auto pe-1">
              <ProblemAlert error={actionError} />
              <TextInput id="item-code" label={t('refData.itemCode')} hint={t('refData.itemCodeHint')} isRequired dir="ltr" isReadonly={!item.isNew} value={item.code}
                error={submitted && !ITEM_CODE.test(item.code) ? t('refData.itemCodeHint') : undefined}
                onChange={(c) => setItem({ ...item, code: c.toLowerCase() })} />
              <LField id="item-labels" label={t('refData.itemLabel')} isRequired showErrors={submitted} value={item.labels} onChange={(labels) => setItem({ ...item, labels })} />
              <TextInput id="item-order" label={t('refData.order')} hint={t('refData.orderHint')} type="number" dir="ltr" value={item.order} onChange={(order) => setItem({ ...item, order })} />
              {list?.parentListCode && (
                <ServerCombobox<ReferenceItem>
                  id="item-parent"
                  label={t('refData.parentItem')}
                  isRequired
                  value={item.parentCode || null}
                  onChange={(v) => setItem({ ...item, parentCode: v ?? '' })}
                  fetcher={parentItemsFetcher}
                  valueOf={(x) => x.code}
                  labelOf={(x) => l(x.labels) || x.code}
                  detailOf={(x) => x.code}
                  error={submitted && !item.parentCode ? t('validation.required') : undefined}
                />
              )}
              <fieldset className="flex flex-col gap-2">
                <legend className="text-sm font-medium">{t('refData.externalCodes')}</legend>
                <p className="text-xs text-muted-foreground">{t('refData.externalCodesHint')}</p>
                {item.externalCodes.map((e, i) => (
                  <div key={i} className="flex items-end gap-2">
                    <TextInput id={`ext-system-${i}`} label={t('refData.externalSystem')} dir="ltr" value={e.system} className="w-40"
                      onChange={(system) => setItem({ ...item, externalCodes: item.externalCodes.map((x, j) => (j === i ? { ...x, system } : x)) })} />
                    <TextInput id={`ext-value-${i}`} label={t('refData.externalValue')} dir="ltr" value={e.value} className="flex-1"
                      onChange={(value) => setItem({ ...item, externalCodes: item.externalCodes.map((x, j) => (j === i ? { ...x, value } : x)) })} />
                    <Button variant="ghost" size="sm" aria-label={t('refData.removeExternal')} onClick={() => setItem({ ...item, externalCodes: item.externalCodes.filter((_, j) => j !== i) })}>
                      <TrashIcon aria-hidden="true" />
                    </Button>
                  </div>
                ))}
                <div>
                  <Button variant="outline" size="sm" onClick={() => setItem({ ...item, externalCodes: [...item.externalCodes, { system: 'outsystems', value: '' }] })}>
                    <PlusIcon aria-hidden="true" />
                    {t('refData.addExternal')}
                  </Button>
                </div>
              </fieldset>
            </div>
          )}
          <DialogFooter>
            <Button variant="outline" onClick={() => setItem(undefined)} disabled={busy}>{t('common.cancel')}</Button>
            <Button onClick={saveItem} disabled={busy}>{busy && <Spinner />}{t('common.save')}</Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      <Dialog open={!!settings} onOpenChange={(open) => !open && setSettings(undefined)}>
        <DialogContent className="sm:max-w-lg">
          <DialogHeader>
            <DialogTitle>{t('refData.editList')}</DialogTitle>
            <DialogDescription>{t('refData.newListLead')}</DialogDescription>
          </DialogHeader>
          {settings && list && (
            <div className="flex flex-col gap-4">
              <ProblemAlert error={actionError} />
              <LField id="settings-name" label={t('refData.listName')} isRequired value={settings.name} onChange={(name) => setSettings({ ...settings, name })} />
              <LField id="settings-description" label={t('refData.listDescription')} multiline value={settings.description} onChange={(description) => setSettings({ ...settings, description })} />
              <TextInput id="settings-parent" label={t('refData.parentList')} hint={list.items.length ? t('refData.parentLocked') : t('refData.parentListHint')} dir="ltr"
                isReadonly={list.items.length > 0} value={settings.parentListCode} onChange={(parentListCode) => setSettings({ ...settings, parentListCode: parentListCode.trim() })} />
            </div>
          )}
          <DialogFooter>
            <Button variant="outline" onClick={() => setSettings(undefined)} disabled={busy}>{t('common.cancel')}</Button>
            <Button
              disabled={busy}
              onClick={() => settings && void run(() => referenceAdminApi.saveList(code, {
                name: settings.name,
                description: Object.values(settings.description).some((v) => v.trim()) ? settings.description : null,
                parentListCode: settings.parentListCode || null,
              }), () => setSettings(undefined))}
            >
              {busy && <Spinner />}
              {t('common.save')}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </Page>
  )
}
