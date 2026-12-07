import { listQuery, catalogAdminApi, profileFieldTitle, profileValueText, useAsync, useLocale } from '@/shared'
import { BuildingsIcon, CertificateIcon, CheckCircleIcon, PauseCircleIcon, PlayCircleIcon, ProhibitIcon, UsersThreeIcon } from '@phosphor-icons/react'
import { useResolvedSchema } from '@dsp/ui'
import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { toast } from 'sonner'
import { P } from '@/access/permissions'
import { useAccess } from '@/access/useAccess'
import { ConfirmDialog } from '@/components/app/ConfirmDialog'
import { CardsSkeleton, DescriptionList, EmptyState, Page, PageHeader, TableCard } from '@/components/app/Page'
import { ProblemAlert } from '@/components/app/ProblemAlert'
import { Spinner } from '@/components/app/Spinner'
import { TextInput } from '@/components/fields'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Table, TableBody, TableCaption, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { useCrumbLabel } from '@/layout/crumbs-context'
import { registryAdminApi, type RegistryEntity } from './api'
import { flattenData } from './data'
import { EntityStatusBadge, ItemStatusBadge } from './parts'

type Action = 'suspend' | 'reactivate' | 'close'

/** One entity: identifiers, profile, representatives, records it holds; staff verify, suspend, reactivate or close it. */
export default function EntityDetail() {
  const { id = '' } = useParams()
  const { t, l, lang, formatDateTime, formatNumber } = useLocale()
  const { has } = useAccess()
  const canManage = has(P.registryManage)
  const { data, error, loading, reload } = useAsync(
    async (signal) => {
      const [entity, items, topics] = await Promise.all([
        registryAdminApi.entity(id, signal),
        registryAdminApi.items(listQuery({ filters: { holderId: [id] }, sort: ['-issuedAt'], pageSize: 50 }), signal),
        catalogAdminApi.topics(signal).catch(() => []),
      ])
      // Only this entity's type (f.code), not the whole list.
      const types = await registryAdminApi.entityTypesPage(listQuery({ filters: { code: [entity.typeCode] }, pageSize: 1 }), signal)
      return { entity, items: items.items, type: types.items.find((x) => x.code === entity.typeCode), topics }
    },
    `reg-entity:${id}`,
  )
  const [org, setOrg] = useState<RegistryEntity>()
  const current = org?.id === id ? org : data?.entity
  const identifierText = current ? Object.values(current.identifiers).join(' · ') : ''
  useCrumbLabel(current ? l(current.name) || identifierText : undefined)
  // Reference-list fields (e.g. legal form) are labelled from the back-office lists in the current language.
  const { schema: profileSchema } = useResolvedSchema(data?.type?.profileSchema, lang)
  const identifierLabel = (key: string) => l(data?.type?.identifiers.find((f) => f.key === key)?.label ?? {}) || key
  // Titles and choice labels come from the type's schema, including fields of conditional (if/then/else) branches.
  const profileRows = (profile: Record<string, unknown>) =>
    Object.entries(profile)
      .filter(([, v]) => v !== null && v !== undefined && v !== '')
      .flatMap(([key, value]) =>
        value && typeof value === 'object' && !Array.isArray(value)
          ? flattenData({ [key]: value }).map(({ key: k, value: v }) => ({ term: k, value: v }))
          : [{ term: profileFieldTitle(profileSchema, key, lang) ?? key, value: profileValueText(profileSchema, key, value, lang, { yes: t('entityCat.yes'), no: t('entityCat.no') }) }],
      )
  const categoryNames = (slugs: string[]) =>
    slugs.length === 0
      ? t('entityCat.all')
      : slugs.map((s) => { const topic = data?.topics.find((x) => x.slug === s); return topic ? l(topic.name) : s }).join(', ')

  const [verifying, setVerifying] = useState(false)
  const [reference, setReference] = useState('')
  const [confirm, setConfirm] = useState<Action>()
  const [busy, setBusy] = useState(false)
  const [actionError, setActionError] = useState<unknown>()

  const run = async (work: () => Promise<RegistryEntity>) => {
    setBusy(true)
    setActionError(undefined)
    try {
      setOrg(await work())
      toast.success(t('toast.saved'))
      setVerifying(false)
      setConfirm(undefined)
    } catch (err) {
      setActionError(err)
      setConfirm(undefined) // the error is shown on the page (the verify dialog shows its own)
    } finally {
      setBusy(false)
    }
  }

  if (loading && !data)
    return (
      <Page>
        <CardsSkeleton count={2} className="lg:grid-cols-2" />
      </Page>
    )

  return (
    <Page>
      <ProblemAlert error={error} actions={<Button size="sm" variant="outline" onClick={reload}>{t('common.retry')}</Button>} />
      {current && data && (
        <>
          <PageHeader
            title={l(current.name) || identifierText}
            description={`${l(current.typeName) || current.typeCode} · ${t('entities.version', { v: formatNumber(current.version) })}`}
            meta={
              <div className="flex flex-wrap items-center gap-2 pt-1">
                <EntityStatusBadge status={current.status} />
                <span className="text-xs text-muted-foreground">{t('apps.updatedAt', { at: formatDateTime(current.updatedAt) })}</span>
              </div>
            }
            actions={
              canManage && (
                <>
                  {current.status === 'PendingVerification' && (
                    <Button
                      onClick={() => {
                        setReference(current.verificationReference ?? '')
                        setActionError(undefined)
                        setVerifying(true)
                      }}
                    >
                      <CheckCircleIcon aria-hidden="true" />
                      {t('registry.verify')}
                    </Button>
                  )}
                  {current.status === 'Active' && (
                    <Button variant="outline" onClick={() => setConfirm('suspend')}>
                      <PauseCircleIcon aria-hidden="true" />
                      {t('registry.suspend')}
                    </Button>
                  )}
                  {current.status === 'Suspended' && (
                    <Button variant="outline" onClick={() => setConfirm('reactivate')}>
                      <PlayCircleIcon aria-hidden="true" />
                      {t('registry.reactivate')}
                    </Button>
                  )}
                  {current.status !== 'Closed' && (
                    <Button variant="outline" className="text-destructive hover:text-destructive" onClick={() => setConfirm('close')}>
                      <ProhibitIcon aria-hidden="true" />
                      {t('registry.close')}
                    </Button>
                  )}
                </>
              )
            }
          />
          {!verifying && <ProblemAlert error={actionError} />}

          <Card>
            <CardHeader>
              <CardTitle className="flex items-center gap-2">
                <BuildingsIcon className="size-5 text-primary" aria-hidden="true" />
                <h2>{t('registry.profile')}</h2>
              </CardTitle>
            </CardHeader>
            <CardContent>
              <DescriptionList
                items={[
                  { term: t('entities.type'), value: l(current.typeName) || current.typeCode },
                  ...Object.entries(current.identifiers).map(([key, value]) => ({ term: identifierLabel(key), value: <span dir="ltr">{value}</span> })),
                  ...profileRows(current.profile),
                  { term: t('entities.verificationReference'), value: current.verificationReference ? <span dir="ltr">{current.verificationReference}</span> : t('common.noValue') },
                  { term: t('registry.registeredAt'), value: formatDateTime(current.createdAt) },
                ]}
              />
            </CardContent>
          </Card>

          <section aria-labelledby="entity-reps" className="flex flex-col gap-3">
            <h2 id="entity-reps" className="flex items-center gap-2 text-base font-semibold">
              <UsersThreeIcon className="size-5 text-primary" aria-hidden="true" />
              {t('registry.representatives')}
            </h2>
            <TableCard>
              <Table>
                <TableCaption className="sr-only">{t('registry.representatives')}</TableCaption>
                <TableHeader>
                  <TableRow className="hover:bg-transparent">
                    <TableHead>{t('registry.repName')}</TableHead>
                    <TableHead>{t('entities.role')}</TableHead>
                    <TableHead>{t('entityCat.repCategories')}</TableHead>
                    <TableHead>{t('registry.repValidUntil')}</TableHead>
                    <TableHead>{t('registry.status')}</TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {current.representatives.map((r) => (
                    <TableRow key={r.id}>
                      <TableCell>
                        <span className="block font-medium">{l(r.name) || r.emiratesId || r.userId}</span>
                        <span className="block font-mono text-xs text-muted-foreground" dir="ltr">
                          {[r.emiratesId, r.userId].filter(Boolean).join(' · ')}
                        </span>
                      </TableCell>
                      <TableCell>
                        <span className="flex flex-wrap items-center gap-1.5">
                          {l(r.roleName) || r.roleCode}
                          {r.isMain && <Badge variant="techblue">{t('registry.repMain')}</Badge>}
                          {r.canManageOthers && <Badge variant="slate">{t('registry.repCanManage')}</Badge>}
                        </span>
                      </TableCell>
                      <TableCell className="max-w-56 whitespace-normal text-xs">{categoryNames(r.allowedCategories)}</TableCell>
                      <TableCell className="text-muted-foreground">{r.validUntil ? formatDateTime(r.validUntil) : t('common.noValue')}</TableCell>
                      <TableCell>{r.isActive ? <Badge variant="green">{t('registry.repActive')}</Badge> : <Badge variant="slate">{t('registry.repInactive')}</Badge>}</TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </TableCard>
          </section>

          <section aria-labelledby="entity-items" className="flex flex-col gap-3">
            <h2 id="entity-items" className="flex items-center gap-2 text-base font-semibold">
              <CertificateIcon className="size-5 text-primary" aria-hidden="true" />
              {t('registry.heldItems')}
            </h2>
            {data.items.length === 0 ? (
              <EmptyState icon={CertificateIcon} title={t('entities.noHeldItems')} />
            ) : (
              <TableCard>
                <Table>
                  <TableCaption className="sr-only">{t('registry.heldItems')}</TableCaption>
                  <TableHeader>
                    <TableRow className="hover:bg-transparent">
                      <TableHead>{t('registry.itemNumber')}</TableHead>
                      <TableHead>{t('registry.itemType')}</TableHead>
                      <TableHead>{t('registry.status')}</TableHead>
                      <TableHead>{t('registry.expires')}</TableHead>
                    </TableRow>
                  </TableHeader>
                  <TableBody>
                    {data.items.map((i) => (
                      <TableRow key={i.id}>
                        <TableCell>
                          <Link to={`/registry/items/${i.id}`} className="font-mono text-xs font-medium text-primary underline-offset-4 hover:underline" dir="ltr">
                            {i.number}
                          </Link>
                        </TableCell>
                        <TableCell>{l(i.typeName) || i.typeCode}</TableCell>
                        <TableCell>
                          <ItemStatusBadge status={i.status} />
                        </TableCell>
                        <TableCell className="text-muted-foreground">{i.expiresAt ? formatDateTime(i.expiresAt) : t('registry.noExpiry')}</TableCell>
                      </TableRow>
                    ))}
                  </TableBody>
                </Table>
              </TableCard>
            )}
          </section>

          <Dialog open={verifying} onOpenChange={(o) => !o && !busy && setVerifying(false)}>
            <DialogContent>
              <form noValidate
                className="flex flex-col gap-4"
                onSubmit={(e) => {
                  e.preventDefault()
                  void run(() => registryAdminApi.verify(current.id, reference.trim() || null))
                }}
              >
                <DialogHeader>
                  <DialogTitle>{t('entities.verifyTitle')}</DialogTitle>
                  <DialogDescription>{t('entities.verifyLead')}</DialogDescription>
                </DialogHeader>
                <ProblemAlert error={actionError} className="my-0" />
                <TextInput id="entity-reference" label={t('entities.verificationReference')} hint={t('entities.verificationReferenceHint')} dir="ltr" value={reference} onChange={setReference} />
                <DialogFooter>
                  <Button type="button" variant="outline" disabled={busy} onClick={() => setVerifying(false)}>
                    {t('common.cancel')}
                  </Button>
                  <Button type="submit" disabled={busy}>
                    {busy && <Spinner />}
                    {t('registry.verify')}
                  </Button>
                </DialogFooter>
              </form>
            </DialogContent>
          </Dialog>

          <ConfirmDialog
            open={!!confirm}
            onOpenChange={(o) => !o && setConfirm(undefined)}
            title={confirm ? t(`entities.confirm.${confirm}Title`) : ''}
            description={confirm ? t(`entities.confirm.${confirm}Text`) : ''}
            confirmLabel={confirm ? t(`registry.${confirm}`) : ''}
            destructive={confirm !== 'reactivate'}
            busy={busy}
            onConfirm={() => confirm && void run(() => registryAdminApi.entityAction(current.id, confirm))}
          />
        </>
      )}
    </Page>
  )
}
