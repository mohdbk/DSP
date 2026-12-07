import { backofficeApi, useAsync, useLocale } from '@/shared'
import { CertificateIcon, ClockCounterClockwiseIcon, FileTextIcon, PencilSimpleLineIcon, TreeStructureIcon } from '@phosphor-icons/react'
import { useState } from 'react'
import { CertificatesCard } from '../certificates/CertificatesCard'
import { Link, useParams } from 'react-router'
import { toast } from 'sonner'
import { P } from '@/access/permissions'
import { useAccess } from '@/access/useAccess'
import { ApplicationDataView } from '@/components/app/ApplicationData'
import { useActorLabel } from '@/components/app/actors'
import { DetailSkeleton, DescriptionList, EmptyState, Page, PageHeader } from '@/components/app/Page'
import { Timeline } from '@/components/app/Timeline'
import { ProblemAlert } from '@/components/app/ProblemAlert'
import { Spinner } from '@/components/app/Spinner'
import { SelectInput, TextAreaInput } from '@/components/fields'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { AlertDialog, AlertDialogContent, AlertDialogDescription, AlertDialogFooter, AlertDialogHeader, AlertDialogTitle } from '@/components/ui/alert-dialog'
import { useCrumbLabel } from '@/layout/crumbs-context'
import { registryAdminApi, type RegistryItem, type RegistryItemStatus } from './api'
import { flattenData, humanizeKey, isoDate } from './data'
import { HolderCell, ItemStatusBadge } from './parts'

/** Status changes staff may make from each status (mirrors RegistryItem.ChangeStatus on the server). */
const NEXT_STATUSES: Record<RegistryItemStatus, RegistryItemStatus[]> = {
  Active: ['Suspended', 'Revoked', 'Cancelled'],
  Suspended: ['Active', 'Revoked', 'Cancelled'],
  Expired: ['Revoked', 'Cancelled'],
  Revoked: [],
  Cancelled: [],
}

/** One registry item: holder, validity, the data it certifies, its history, parent and children; staff change its status. */
export default function ItemDetail() {
  const { id = '' } = useParams()
  const { t, l, formatDateTime, formatDate } = useLocale()
  const { has } = useAccess()
  const { data, error, loading, reload } = useAsync(
    async (signal) => {
      const item = await registryAdminApi.item(id, signal)
      // The issuing application carries the form the data was entered on: its labels make the data readable.
      const [parent, source] = await Promise.all([
        item.parentItemId ? registryAdminApi.item(item.parentItemId, signal).catch(() => null) : Promise.resolve(null),
        item.sourceApplicationId && has(P.applicationsView) ? backofficeApi.application(item.sourceApplicationId, signal).catch(() => null) : Promise.resolve(null),
      ])
      return { item, parent, source }
    },
    `reg-item:${id}`,
  )
  const [updated, setUpdated] = useState<RegistryItem>()
  const item = updated?.id === id ? updated : data?.item
  useCrumbLabel(item?.number)

  const [changing, setChanging] = useState<{ status: RegistryItemStatus; note: string }>()
  const [busy, setBusy] = useState(false)
  const [touched, setTouched] = useState(false)
  // Revoking, suspending or cancelling a record needs a reason (it goes into the record's history and its certificates).
  const reasonRequired = !!changing && changing.status !== 'Active'
  const missingReason = reasonRequired && !changing?.note.trim()
  const actor = useActorLabel(data?.source ? { [data.source.applicant.userId ?? '']: l(data.source.applicant.name) } : {})
  const [saveError, setSaveError] = useState<unknown>()
  const options = item ? NEXT_STATUSES[item.status] ?? [] : []

  const save = async () => {
    if (!item || !changing) return
    setTouched(true)
    if (missingReason) {
      document.getElementById('item-status-note')?.focus()
      return
    }
    setBusy(true)
    setSaveError(undefined)
    try {
      setUpdated(await registryAdminApi.changeItemStatus(item.id, changing.status, changing.note.trim() || null))
      toast.success(t('toast.saved'))
      setChanging(undefined)
    } catch (err) {
      setSaveError(err)
    } finally {
      setBusy(false)
    }
  }

  if (loading && !data)
    return (
      <Page>
        <DetailSkeleton />
      </Page>
    )

  const rows = item ? flattenData(item.data) : []
  return (
    <Page>
      <ProblemAlert error={error} actions={<Button size="sm" variant="outline" onClick={reload}>{t('common.retry')}</Button>} />
      {item && (
        <>
          <PageHeader
            title={<span dir="ltr">{item.number}</span>}
            description={l(item.typeName) || item.typeCode}
            meta={
              <div className="flex flex-wrap items-center gap-2 pt-1">
                <ItemStatusBadge status={item.status} />
              </div>
            }
            actions={
              has(P.registryManage) &&
              options.length > 0 && (
                <Button
                  variant="outline"
                  onClick={() => {
                    setSaveError(undefined)
                    setTouched(false)
                    setChanging({ status: options[0], note: '' })
                  }}
                >
                  <PencilSimpleLineIcon aria-hidden="true" />
                  {t('registry.changeStatus')}
                </Button>
              )
            }
          />

          <div className="grid items-start gap-6 lg:grid-cols-5">
            <div className="flex min-w-0 flex-col gap-6 lg:col-span-3">
              <Card>
                <CardHeader>
                  <CardTitle className="flex items-center gap-2">
                    <CertificateIcon className="size-5 text-primary" aria-hidden="true" />
                    <h2>{t('registry.itemDetails')}</h2>
                  </CardTitle>
                </CardHeader>
                <CardContent>
                  <DescriptionList
                    items={[
                      { term: t('registry.holder'), value: <HolderCell holder={item.holder} /> },
                      {
                        term: t('registry.holderVersion'),
                        value: item.holder.entityVersion ? t('entities.version', { v: item.holder.entityVersion }) : t('common.noValue'),
                      },
                      { term: t('registry.issued'), value: formatDateTime(item.issuedAt) },
                      { term: t('registry.expires'), value: item.expiresAt ? formatDateTime(item.expiresAt) : t('registry.noExpiry') },
                      ...(item.verificationCode
                        ? [{ term: t('registry.verificationCode'), value: <span dir="ltr" className="font-mono">{item.verificationCode}</span> }]
                        : []),
                      {
                        term: t('registry.sourceApplication'),
                        value: item.sourceApplicationId ? (
                          <Link to={`/applications/${item.sourceApplicationId}`} className="text-primary underline-offset-4 hover:underline">
                            {t('registry.openApplication')}
                          </Link>
                        ) : (
                          t('common.noValue')
                        ),
                      },
                      {
                        term: t('registry.parentItem'),
                        value: item.parentItemId ? (
                          <Link to={`/registry/items/${item.parentItemId}`} className="font-mono text-xs text-primary underline-offset-4 hover:underline" dir="ltr">
                            {data?.parent?.number ?? item.parentItemId}
                          </Link>
                        ) : (
                          t('common.noValue')
                        ),
                      },
                    ]}
                  />
                </CardContent>
              </Card>

              <Card>
                <CardHeader>
                  <CardTitle className="flex items-center gap-2">
                    <FileTextIcon className="size-5 text-primary" aria-hidden="true" />
                    <h2>{t('registry.itemData')}</h2>
                  </CardTitle>
                  <CardDescription>{t('registry.itemDataHint')}</CardDescription>
                </CardHeader>
                <CardContent>
                  {rows.length === 0 ? (
                    <p className="text-sm text-muted-foreground">{t('registry.noData')}</p>
                  ) : data?.source?.form ? (
                    <ApplicationDataView form={data.source.form} data={item.data} />
                  ) : (
                    <DescriptionList
                      items={rows.map((r) => ({
                        term: humanizeKey(r.key),
                        value: r.value ? (isoDate.test(r.value) ? formatDate(r.value) : r.value) : t('common.noValue'),
                      }))}
                    />
                  )}
                </CardContent>
              </Card>

              <Card>
                <CardHeader>
                  <CardTitle className="flex items-center gap-2">
                    <TreeStructureIcon className="size-5 text-primary" aria-hidden="true" />
                    <h2>{t('registry.children')}</h2>
                  </CardTitle>
                  <CardDescription>{t('registry.childrenHint')}</CardDescription>
                </CardHeader>
                <CardContent>
                  {item.children.length === 0 ? (
                    <p className="text-sm text-muted-foreground">{t('registry.noChildren')}</p>
                  ) : (
                    <ul className="flex flex-col divide-y">
                      {item.children.map((c) => (
                        <li key={c.id} className="flex flex-wrap items-center justify-between gap-2 py-2">
                          <span className="flex flex-col">
                            <Link to={`/registry/items/${c.id}`} className="font-mono text-xs font-medium text-primary underline-offset-4 hover:underline" dir="ltr">
                              {c.number}
                            </Link>
                            <span className="text-xs text-muted-foreground">{l(c.typeName) || c.typeCode}</span>
                          </span>
                          <ItemStatusBadge status={c.status} />
                        </li>
                      ))}
                    </ul>
                  )}
                </CardContent>
              </Card>
            </div>

            <Card className="min-w-0 lg:sticky lg:top-20 lg:col-span-2">
              <CardHeader>
                <CardTitle className="flex items-center gap-2">
                  <ClockCounterClockwiseIcon className="size-5 text-primary" aria-hidden="true" />
                  <h2>{t('registry.history')}</h2>
                </CardTitle>
              </CardHeader>
              <CardContent>
                {item.history.length === 0 ? (
                  <EmptyState icon={ClockCounterClockwiseIcon} title={t('registry.noHistory')} />
                ) : (
                  <Timeline
                    entries={[...item.history].reverse().map((h, i) => ({
                      key: `${h.at}-${i}`,
                      title: t(`registry.itemAction.${h.action}`, { defaultValue: h.action }),
                      badge: <ItemStatusBadge status={h.status} />,
                      meta: (
                        <>
                          {formatDateTime(h.at)} · <span dir="auto">{actor(h.by)}</span>
                        </>
                      ),
                      body: (
                        <>
                          {h.expiresAt && <p className="text-xs text-muted-foreground">{t('registry.validUntil', { at: formatDateTime(h.expiresAt) })}</p>}
                          {h.note && <p className="mt-1 text-sm whitespace-pre-wrap">{h.note}</p>}
                          {h.applicationId && (
                            <Link to={`/applications/${h.applicationId}`} className="text-xs text-primary underline-offset-4 hover:underline">
                              {t('registry.openApplication')}
                            </Link>
                          )}
                        </>
                      ),
                    }))}
                  />
                )}
              </CardContent>
            </Card>
          </div>

          <CertificatesCard itemId={item.id} />

          <AlertDialog open={!!changing} onOpenChange={(o) => !o && !busy && setChanging(undefined)}>
            <AlertDialogContent>
              {changing && (
                <form noValidate
                  className="flex flex-col gap-4"
                  onSubmit={(e) => {
                    e.preventDefault()
                    void save()
                  }}
                >
                  <AlertDialogHeader>
                    <AlertDialogTitle>{t('registry.changeStatusTitle', { number: item.number })}</AlertDialogTitle>
                    <AlertDialogDescription>
                      {t('recordStatus.lead', { number: item.number, holder: l(item.holder.name) || item.holder.id })}
                    </AlertDialogDescription>
                  </AlertDialogHeader>
                  <ProblemAlert error={saveError} className="my-0" />
                  <SelectInput
                    id="item-new-status"
                    label={t('registry.newStatus')}
                    isRequired
                    value={changing.status}
                    onChange={(v) => setChanging({ ...changing, status: v as RegistryItemStatus })}
                    options={options.map((s) => ({ value: s, label: s === 'Active' ? t('registry.resume') : t(`registry.itemStatus.${s}`) }))}
                  />
                  <TextAreaInput
                    id="item-status-note"
                    label={reasonRequired ? t('recordStatus.reason') : t('registry.statusNote')}
                    hint={reasonRequired ? t('recordStatus.reasonHint') : t('registry.statusNoteHint')}
                    isRequired={reasonRequired}
                    rows={3}
                    value={changing.note}
                    onChange={(note) => setChanging({ ...changing, note })}
                    onBlur={() => setTouched(true)}
                    error={touched && missingReason ? t('recordStatus.reasonRequired') : undefined}
                  />
                  <AlertDialogFooter>
                    <Button type="button" variant="outline" disabled={busy} onClick={() => setChanging(undefined)}>
                      {t('common.cancel')}
                    </Button>
                    <Button type="submit" variant={changing.status === 'Revoked' || changing.status === 'Cancelled' ? 'destructive' : 'default'} disabled={busy}>
                      {busy && <Spinner />}
                      {changing.status === 'Active' ? t('registry.resume') : t('recordStatus.confirm', { status: t(`registry.itemStatus.${changing.status}`) })}
                    </Button>
                  </AlertDialogFooter>
                </form>
              )}
            </AlertDialogContent>
          </AlertDialog>
        </>
      )}
    </Page>
  )
}
