import { fetchList, useLocale, useServerList, type CertificateTemplate, type L, type ListQuery } from '@/shared'
import { PencilSimpleIcon, PlusIcon, StackIcon } from '@phosphor-icons/react'
import { useCallback, useState } from 'react'
import { toast } from 'sonner'
import { P } from '@/access/permissions'
import { useAccess } from '@/access/useAccess'
import { DataTable } from '@/components/app/DataTable'
import { ProblemAlert } from '@/components/app/ProblemAlert'
import { Page, PageHeader } from '@/components/app/Page'
import { ServerCombobox, ServerMultiCombobox } from '@/components/app/ServerCombobox'
import { ToneBadge } from '@/components/app/StatusBadges'
import { useLabels } from '@/components/app/useLabels'
import { Spinner } from '@/components/app/Spinner'
import { CheckboxInput, LField, SelectInput, TextInput } from '@/components/fields'
import { useEmptyL } from '@/components/useEmptyL'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { HOLDER_KINDS, registryAdminApi, type EntityType, type HolderKinds, type RegistryItemType } from './api'

interface Draft {
  isNew: boolean
  code: string
  name: L
  description: L
  numberPrefix: string
  validityMonths: string
  maxTermMonths: string
  /** Comma-separated days before expiry, e.g. "60, 30, 7". */
  reminderDays: string
  reminderTitle: L
  reminderBody: L
  holders: HolderKinds
  /** Entity types allowed to hold the record; empty = any entity type. */
  holderEntityTypes: string[]
  parentTypeCode: string
  /** Certificate layout code; '' = none. */
  certificateTemplateCode: string
  isActive: boolean
}

/** "60, 30, 7" → [60, 30, 7] (positive whole days, distinct). */
const parseDays = (value: string) => [...new Set(value.split(/[,\s]+/).map((d) => Number(d)).filter((d) => Number.isInteger(d) && d > 0))]
const isBlank = (text: L) => Object.values(text).every((v) => !v?.trim())

/** Kinds of registry items (licence, branch, certificate, registration…): numbering, validity, who may hold them, parent type. */
export default function ItemTypes() {
  const { t, l, formatNumber } = useLocale()
  const { has } = useAccess()
  const emptyL = useEmptyL()
  const canEdit = has(P.registryTypesManage)
  const fetcher = useCallback((query: ListQuery, signal: AbortSignal) => registryAdminApi.itemTypesPage(query, signal), [])
  const list = useServerList<RegistryItemType>(fetcher, { defaults: { sort: ['code'] } })
  const reload = list.reload
  const layoutsFetcher = useCallback((query: ListQuery, signal: AbortSignal) => fetchList<CertificateTemplate>('/documents/admin/certificate-templates', query, signal), [])
  const [editing, setEditing] = useState<Draft>()
  const [busy, setBusy] = useState(false)
  const [saveError, setSaveError] = useState<unknown>()
  const [submitted, setSubmitted] = useState(false)
  const typeName = useLabels(registryAdminApi.itemTypesPage, (list.data?.items ?? []).map((x) => x.parentTypeCode ?? ''), (x) => x.code, (x) => l(x.name))
  const entityTypeName = useLabels(registryAdminApi.entityTypesPage, editing?.holderEntityTypes ?? [], (x) => x.code, (x) => l(x.name))

  const open = (type?: RegistryItemType) => {
    setSaveError(undefined)
    setSubmitted(false)
    setEditing(
      type
        ? {
            isNew: false,
            code: type.code,
            name: type.name,
            description: type.description ?? emptyL(),
            numberPrefix: type.numberPrefix,
            validityMonths: type.validityMonths ? String(type.validityMonths) : '',
            maxTermMonths: type.maxTermMonths ? String(type.maxTermMonths) : '',
            reminderDays: (type.reminderDays ?? []).join(', '),
            reminderTitle: type.reminderTitle ?? emptyL(),
            reminderBody: type.reminderBody ?? emptyL(),
            holders: type.holders,
            holderEntityTypes: type.holderEntityTypes ?? [],
            parentTypeCode: type.parentTypeCode ?? '',
            certificateTemplateCode: type.certificateTemplateCode ?? '',
            isActive: type.isActive,
          }
        : { isNew: true, code: '', name: emptyL(), description: emptyL(), numberPrefix: '', validityMonths: '12', maxTermMonths: '', reminderDays: '', reminderTitle: emptyL(), reminderBody: emptyL(), holders: 'Entity', holderEntityTypes: [], parentTypeCode: '', certificateTemplateCode: '', isActive: true },
    )
  }

  const save = async () => {
    if (!editing) return
    setSubmitted(true)
    setBusy(true)
    setSaveError(undefined)
    try {
      const hasDescription = Object.values(editing.description).some((v) => v.trim())
      await registryAdminApi.saveItemType(editing.code, {
        name: editing.name,
        description: hasDescription ? editing.description : null,
        numberPrefix: editing.numberPrefix,
        validityMonths: editing.validityMonths.trim() ? Math.round(Number(editing.validityMonths)) : null,
        maxTermMonths: editing.maxTermMonths.trim() ? Math.round(Number(editing.maxTermMonths)) : null,
        reminderDays: editing.validityMonths.trim() ? parseDays(editing.reminderDays) : [],
        reminderTitle: isBlank(editing.reminderTitle) ? null : editing.reminderTitle,
        reminderBody: isBlank(editing.reminderBody) ? null : editing.reminderBody,
        holders: editing.holders,
        holderEntityTypes: editing.holders === 'Person' ? [] : editing.holderEntityTypes,
        isActive: editing.isActive,
        parentTypeCode: editing.parentTypeCode || null,
        certificateTemplateCode: editing.certificateTemplateCode || null,
      })
      toast.success(t('toast.saved'))
      setEditing(undefined)
      reload()
    } catch (err) {
      setSaveError(err)
    } finally {
      setBusy(false)
    }
  }

  return (
    <Page>
      <PageHeader
        title={t('registry.typesTitle')}
        description={t('registry.typesLead')}
        actions={
          canEdit && (
            <Button onClick={() => open()}>
              <PlusIcon aria-hidden="true" />
              {t('registry.newType')}
            </Button>
          )
        }
      />
      <DataTable
        id="record-types"
        list={list}
        caption={t('registry.typesTitle')}
        columns={[
          {
            id: 'name',
            header: t('registry.typeName'),
            sortable: true,
            cell: (tp: RegistryItemType) => (
              <div className="min-w-0">
                <Button variant="link" className="h-auto p-0 font-medium text-foreground" onClick={() => open(tp)} disabled={!canEdit}>
                  {l(tp.name) || tp.code}
                </Button>
                <span dir="ltr" className="block font-mono text-xs text-muted-foreground">
                  {tp.code}
                </span>
              </div>
            ),
          },
          {
            id: 'numberPrefix',
            header: t('registry.numberPrefix'),
            sortable: true,
            hideBelow: 'md',
            cell: (tp: RegistryItemType) => (
              <span dir="ltr" className="font-mono text-xs">
                {tp.numberPrefix}
              </span>
            ),
          },
          {
            id: 'validity',
            header: t('registry.validity'),
            hideBelow: 'lg',
            cell: (tp: RegistryItemType) => (
              <span className="tabular-nums">
                {tp.validityMonths ? t('registry.months', { count: tp.validityMonths, n: formatNumber(tp.validityMonths) }) : t('registry.noExpiry')}
                {tp.maxTermMonths && tp.maxTermMonths !== tp.validityMonths ? <span className="ms-1 text-muted-foreground">{t('registry.upToMonths', { n: formatNumber(tp.maxTermMonths) })}</span> : null}
              </span>
            ),
          },
          { id: 'holders', header: t('registry.holders'), hideBelow: 'xl', cell: (tp: RegistryItemType) => t(`entities.holderKinds.${tp.holders}`, { defaultValue: tp.holders }) },
          { id: 'parentTypeCode', header: t('registry.parentType'), hideBelow: 'xl', cell: (tp: RegistryItemType) => <span className="text-muted-foreground">{tp.parentTypeCode ? typeName(tp.parentTypeCode) : t('common.noValue')}</span> },
          { id: 'isActive', header: t('connections.state'), cell: (tp: RegistryItemType) => <ToneBadge tone={tp.isActive ? 'green' : 'slate'} label={tp.isActive ? t('connections.active') : t('registry.inactive')} /> },
        ]}
        rowKey={(tp) => tp.code}
        filters={[
          { field: 'isActive', label: t('connections.state'), kind: 'select', options: [{ value: 'true', label: t('connections.active') }, { value: 'false', label: t('registry.inactive') }] },
          { field: 'hasCertificate', label: t('registryCert.layout'), kind: 'boolean' },
        ]}
        rowActions={canEdit ? (tp) => [{ label: t('common.edit'), icon: PencilSimpleIcon, onSelect: () => open(tp) }] : undefined}
        empty={{ icon: StackIcon, title: t('registry.noTypes') }}
      />

      <Dialog open={!!editing} onOpenChange={(o) => !o && !busy && setEditing(undefined)}>
        <DialogContent size="lg">
          {editing && (
            <form noValidate
              className="flex flex-col gap-4"
              onSubmit={(e) => {
                e.preventDefault()
                void save()
              }}
            >
              <DialogHeader>
                <DialogTitle>{editing.isNew ? t('registry.newType') : t('registry.editType')}</DialogTitle>
                <DialogDescription>{t('registry.typesLead')}</DialogDescription>
              </DialogHeader>
              <ProblemAlert error={saveError} className="my-0" />
              <div className="grid gap-4 sm:grid-cols-2">
                <TextInput
                  id="type-code"
                  label={t('registry.typeCode')}
                  hint={t('registry.typeCodeHint')}
                  isRequired
                  isReadonly={!editing.isNew}
                  dir="ltr"
                  value={editing.code}
                  onChange={(code) => setEditing({ ...editing, code: code.toLowerCase().replace(/[^a-z0-9-]/g, '-') })}
                />
                <TextInput
                  id="type-prefix"
                  label={t('registry.numberPrefix')}
                  hint={t('registry.numberPrefixHint')}
                  isRequired
                  dir="ltr"
                  value={editing.numberPrefix}
                  onChange={(v) => setEditing({ ...editing, numberPrefix: v.toUpperCase().replace(/[^A-Z0-9]/g, '') })}
                />
              </div>
              <LField id="type-name" label={t('registry.typeName')} isRequired showErrors={submitted} value={editing.name} onChange={(name) => setEditing({ ...editing, name })} />
              <LField id="type-description" label={t('registry.typeDescription')} multiline value={editing.description} onChange={(description) => setEditing({ ...editing, description })} />
              <div className="grid gap-4 sm:grid-cols-3">
                <TextInput id="type-validity" label={t('registry.validity')} hint={t('registry.validityHint')} type="number" dir="ltr" value={editing.validityMonths} onChange={(validityMonths) => setEditing({ ...editing, validityMonths })} />
                <TextInput id="type-max-term" label={t('registry.maxTerm')} hint={t('registry.maxTermHint')} type="number" dir="ltr" value={editing.maxTermMonths} isDisabled={!editing.validityMonths.trim()} onChange={(maxTermMonths) => setEditing({ ...editing, maxTermMonths })} />
                <SelectInput
                  id="type-holders"
                  label={t('registry.holders')}
                  isRequired
                  value={editing.holders}
                  onChange={(v) => setEditing({ ...editing, holders: v as HolderKinds })}
                  options={HOLDER_KINDS.map((h) => ({ value: h, label: t(`entities.holderKinds.${h}`) }))}
                />
                <ServerCombobox<RegistryItemType>
                  id="type-parent"
                  label={t('registry.parentType')}
                  hint={t('registry.parentTypeHint')}
                  value={editing.parentTypeCode || null}
                  onChange={(v) => setEditing({ ...editing, parentTypeCode: v ?? '' })}
                  fetcher={registryAdminApi.itemTypesPage}
                  valueOf={(x) => x.code}
                  labelOf={(x) => l(x.name) || x.code}
                  detailOf={(x) => x.code}
                  placeholder={t('registry.noParent')}
                  allowClear
                />
              </div>
              {editing.holders !== 'Person' && (
                <ServerMultiCombobox<EntityType>
                  id="type-holder-types"
                  label={t('entities.holderEntityTypes')}
                  hint={t('entities.holderEntityTypesHint')}
                  values={editing.holderEntityTypes}
                  onChange={(holderEntityTypes) => setEditing({ ...editing, holderEntityTypes })}
                  labelFor={entityTypeName}
                  fetcher={registryAdminApi.entityTypesPage}
                  valueOf={(x) => x.code}
                  labelOf={(x) => l(x.name) || x.code}
                  detailOf={(x) => x.code}
                />
              )}
              {editing.validityMonths.trim() && (
                <fieldset className="flex flex-col gap-3 rounded-lg border border-dashed p-3">
                  <legend className="px-1 text-sm font-medium">{t('registry.remindersLegend')}</legend>
                  <TextInput
                    id="type-reminders"
                    label={t('registry.reminderDays')}
                    hint={t('registry.reminderDaysHint')}
                    dir="ltr"
                    value={editing.reminderDays}
                    onChange={(reminderDays) => setEditing({ ...editing, reminderDays: reminderDays.replace(/[^0-9, ]/g, '') })}
                  />
                  {parseDays(editing.reminderDays).length > 0 && (
                    <>
                      <LField id="type-reminder-title" label={t('registry.reminderTitle')} hint={t('registry.reminderTextHint')} value={editing.reminderTitle} onChange={(reminderTitle) => setEditing({ ...editing, reminderTitle })} />
                      <LField id="type-reminder-body" label={t('registry.reminderBody')} hint={t('registry.reminderTextHint')} multiline value={editing.reminderBody} onChange={(reminderBody) => setEditing({ ...editing, reminderBody })} />
                    </>
                  )}
                </fieldset>
              )}
              <ServerCombobox<CertificateTemplate>
                id="type-certificate"
                label={t('registryCert.layout')}
                hint={t('registryCert.layoutHint')}
                value={editing.certificateTemplateCode || null}
                onChange={(v) => setEditing({ ...editing, certificateTemplateCode: v ?? '' })}
                fetcher={layoutsFetcher}
                valueOf={(x) => x.code}
                labelOf={(x) => l(x.name) || x.code}
                detailOf={(x) => x.code}
                filters={{ isActive: ['true'] }}
                placeholder={t('registryCert.none')}
                allowClear
              />
              <CheckboxInput id="type-active" label={t('registry.typeActive')} description={t('registry.typeActiveHint')} checked={editing.isActive} onChange={(isActive) => setEditing({ ...editing, isActive })} />
              <DialogFooter>
                <Button type="button" variant="outline" disabled={busy} onClick={() => setEditing(undefined)}>
                  {t('common.cancel')}
                </Button>
                <Button type="submit" disabled={busy}>
                  {busy && <Spinner />}
                  {t('common.save')}
                </Button>
              </DialogFooter>
            </form>
          )}
        </DialogContent>
      </Dialog>
    </Page>
  )
}
