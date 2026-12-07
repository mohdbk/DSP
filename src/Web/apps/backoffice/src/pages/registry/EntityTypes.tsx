import { fetchList, useLocale, useServerList, type AdminServiceSummary, type L, type ListQuery } from '@/shared'
import { BuildingsIcon, PencilSimpleIcon, PlusIcon, TrashIcon } from '@phosphor-icons/react'
import { useCallback, useState } from 'react'
import { toast } from 'sonner'
import { P } from '@/access/permissions'
import { useAccess } from '@/access/useAccess'
import { DataTable } from '@/components/app/DataTable'
import { Page, PageHeader } from '@/components/app/Page'
import { ServerCombobox } from '@/components/app/ServerCombobox'
import { ToneBadge } from '@/components/app/StatusBadges'
import { ProblemAlert } from '@/components/app/ProblemAlert'
import { Spinner } from '@/components/app/Spinner'
import { CheckboxInput, LField, TextAreaInput, TextInput } from '@/components/fields'
import { useEmptyL } from '@/components/useEmptyL'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { registryAdminApi, type EntityIdentifier, type EntityRole, type EntityType, type LookupConnector } from './api'

interface Draft {
  isNew: boolean
  code: string
  name: L
  description: L
  identifiers: EntityIdentifier[]
  roles: EntityRole[]
  requiresVerification: boolean
  isActive: boolean
  registrationServiceCode: string
  lookupConnectorCode: string
  /** JSON text of the profile schema / UI schema (validated before saving). */
  profileSchema: string
  profileUiSchema: string
}

const DEFAULT_SCHEMA = '{\n  "type": "object",\n  "properties": {}\n}'

/** JSON text → object, or undefined when it is not a JSON object. */
function parseObject(text: string): Record<string, unknown> | undefined {
  try {
    const value: unknown = JSON.parse(text || '{}')
    return value && typeof value === 'object' && !Array.isArray(value) ? (value as Record<string, unknown>) : undefined
  } catch {
    return undefined
  }
}

/**
 * Kinds of entity people act for (organisation, establishment, association, family file…): identifying fields, the profile
 * form (JSON Schema), verification and representative roles. Adding a kind here needs no code change.
 */
export default function EntityTypes() {
  const { t, l } = useLocale()
  const { has } = useAccess()
  const emptyL = useEmptyL()
  const canEdit = has(P.registryTypesManage)
  const fetcher = useCallback((query: ListQuery, signal: AbortSignal) => registryAdminApi.entityTypesPage(query, signal), [])
  const list = useServerList<EntityType>(fetcher, { defaults: { sort: ['code'] } })
  const reload = list.reload
  const servicesFetcher = useCallback((query: ListQuery, signal: AbortSignal) => fetchList<AdminServiceSummary>('/catalog/admin/services', query, signal), [])
  const [editing, setEditing] = useState<Draft>()
  const [busy, setBusy] = useState(false)
  const [saveError, setSaveError] = useState<unknown>()
  const [submitted, setSubmitted] = useState(false)

  const open = (type?: EntityType) => {
    setSaveError(undefined)
    setSubmitted(false)
    setEditing(
      type
        ? {
            isNew: false,
            code: type.code,
            name: type.name,
            description: type.description ?? emptyL(),
            identifiers: type.identifiers.map((i) => ({ ...i, pattern: i.pattern ?? '' })),
            roles: type.roles,
            requiresVerification: type.requiresVerification,
            isActive: type.isActive,
            registrationServiceCode: type.registrationServiceCode ?? '',
            lookupConnectorCode: type.lookupConnectorCode ?? '',
            profileSchema: JSON.stringify(type.profileSchema ?? {}, null, 2),
            profileUiSchema: JSON.stringify(type.profileUiSchema ?? {}, null, 2),
          }
        : {
            isNew: true,
            code: '',
            name: emptyL(),
            description: emptyL(),
            identifiers: [{ key: '', label: emptyL(), pattern: '', upperCase: true }],
            roles: [
              { code: 'owner', name: emptyL(), isOwner: true, canManageOthers: true },
              { code: 'delegate', name: emptyL(), isOwner: false, canManageOthers: false },
            ],
            requiresVerification: true,
            isActive: true,
            registrationServiceCode: '',
            lookupConnectorCode: '',
            profileSchema: DEFAULT_SCHEMA,
            profileUiSchema: '{}',
          },
    )
  }

  const schemaError = editing && !parseObject(editing.profileSchema) ? t('entities.jsonObjectError') : undefined
  const uiSchemaError = editing && !parseObject(editing.profileUiSchema) ? t('entities.jsonObjectError') : undefined

  const save = async () => {
    if (!editing) return
    setSubmitted(true)
    const schema = parseObject(editing.profileSchema)
    const ui = parseObject(editing.profileUiSchema)
    if (!schema || !ui) return
    setBusy(true)
    setSaveError(undefined)
    try {
      const hasDescription = Object.values(editing.description).some((v) => v?.trim())
      await registryAdminApi.saveEntityType(editing.code, {
        name: editing.name,
        description: hasDescription ? editing.description : null,
        identifiers: editing.identifiers.map((i) => ({ ...i, key: i.key.trim(), pattern: i.pattern?.trim() || null })),
        roles: editing.roles.map((r) => ({ ...r, code: r.code.trim(), maxAuthorizationMonths: r.maxAuthorizationMonths || null })),
        profileSchema: schema,
        profileUiSchema: ui,
        requiresVerification: editing.requiresVerification,
        isActive: editing.isActive,
        registrationServiceCode: editing.registrationServiceCode.trim() || null,
        lookupConnectorCode: editing.lookupConnectorCode || null,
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

  const setIdentifier = (index: number, patch: Partial<EntityIdentifier>) =>
    editing && setEditing({ ...editing, identifiers: editing.identifiers.map((x, i) => (i === index ? { ...x, ...patch } : x)) })
  const setRole = (index: number, patch: Partial<EntityRole>) =>
    editing &&
    setEditing({
      ...editing,
      roles: editing.roles.map((x, i) => (i === index ? { ...x, ...patch } : patch.isOwner ? { ...x, isOwner: false } : x)),
    })

  return (
    <Page>
      <PageHeader
        title={t('entities.typesTitle')}
        description={t('entities.typesLead')}
        actions={
          canEdit && (
            <Button onClick={() => open()}>
              <PlusIcon aria-hidden="true" />
              {t('entities.newType')}
            </Button>
          )
        }
      />
      <DataTable
        id="entity-types"
        list={list}
        caption={t('entities.typesTitle')}
        columns={[
          {
            id: 'name',
            header: t('registry.typeName'),
            sortable: true,
            cell: (tp: EntityType) => (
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
          { id: 'identifiers', header: t('entities.identifiers'), hideBelow: 'lg', className: 'max-w-64 whitespace-normal', cell: (tp: EntityType) => tp.identifiers.map((i) => l(i.label) || i.key).join(' · ') },
          { id: 'roles', header: t('entities.roles'), hideBelow: 'xl', className: 'max-w-64 whitespace-normal', cell: (tp: EntityType) => tp.roles.map((r) => l(r.name) || r.code).join(' · ') },
          { id: 'requiresVerification', header: t('entities.verification'), hideBelow: 'md', cell: (tp: EntityType) => (tp.requiresVerification ? t('entities.verificationRequired') : t('entities.verificationNone')) },
          { id: 'isActive', header: t('connections.state'), cell: (tp: EntityType) => <ToneBadge tone={tp.isActive ? 'green' : 'slate'} label={tp.isActive ? t('connections.active') : t('registry.inactive')} /> },
        ]}
        rowKey={(tp) => tp.code}
        filters={[
          { field: 'isActive', label: t('connections.state'), kind: 'select', options: [{ value: 'true', label: t('connections.active') }, { value: 'false', label: t('registry.inactive') }] },
          { field: 'requiresVerification', label: t('entities.verification'), kind: 'boolean' },
        ]}
        rowActions={canEdit ? (tp) => [{ label: t('common.edit'), icon: PencilSimpleIcon, onSelect: () => open(tp) }] : undefined}
        empty={{ icon: BuildingsIcon, title: t('entities.noTypes') }}
      />

      <Dialog open={!!editing} onOpenChange={(o) => !o && !busy && setEditing(undefined)}>
        <DialogContent size="xl">
          {editing && (
            <form noValidate
              className="flex flex-col gap-4"
              onSubmit={(e) => {
                e.preventDefault()
                void save()
              }}
            >
              <DialogHeader>
                <DialogTitle>{editing.isNew ? t('entities.newType') : t('entities.editType')}</DialogTitle>
                <DialogDescription>{t('entities.typesLead')}</DialogDescription>
              </DialogHeader>
              <ProblemAlert error={saveError} className="my-0" />
              <TextInput
                id="etype-code"
                label={t('registry.typeCode')}
                hint={t('entities.typeCodeHint')}
                isRequired
                isReadonly={!editing.isNew}
                dir="ltr"
                value={editing.code}
                onChange={(code) => setEditing({ ...editing, code: code.toLowerCase().replace(/[^a-z0-9-]/g, '-') })}
              />
              <LField id="etype-name" label={t('registry.typeName')} isRequired showErrors={submitted} value={editing.name} onChange={(name) => setEditing({ ...editing, name })} />
              <LField id="etype-description" label={t('registry.typeDescription')} multiline value={editing.description} onChange={(description) => setEditing({ ...editing, description })} />

              <fieldset className="flex flex-col gap-3 rounded-lg border border-dashed p-3">
                <legend className="px-1 text-sm font-medium">{t('entities.identifiers')}</legend>
                <p className="text-xs text-muted-foreground">{t('entities.identifiersHint')}</p>
                {editing.identifiers.map((field, i) => (
                  <div key={i} className="flex flex-col gap-3 rounded-md bg-muted/40 p-3">
                    <div className="grid gap-3 sm:grid-cols-[1fr_1fr_auto]">
                      <TextInput id={`etype-id-key-${i}`} label={t('entities.fieldKey')} hint={t('entities.fieldKeyHint')} isRequired dir="ltr" value={field.key} onChange={(key) => setIdentifier(i, { key: key.replace(/[^A-Za-z0-9]/g, '') })} />
                      <TextInput id={`etype-id-pattern-${i}`} label={t('entities.fieldPattern')} hint={t('entities.fieldPatternHint')} dir="ltr" value={field.pattern ?? ''} onChange={(pattern) => setIdentifier(i, { pattern })} />
                      <div className="flex items-end">
                        <Button
                          type="button"
                          variant="ghost"
                          size="sm"
                          className="text-destructive hover:text-destructive"
                          disabled={editing.identifiers.length <= 1}
                          onClick={() => setEditing({ ...editing, identifiers: editing.identifiers.filter((_, j) => j !== i) })}
                        >
                          <TrashIcon aria-hidden="true" />
                          <span className="sr-only">{t('common.remove')}</span>
                        </Button>
                      </div>
                    </div>
                    <LField id={`etype-id-label-${i}`} label={t('entities.fieldLabel')} isRequired showErrors={submitted} value={field.label} onChange={(label) => setIdentifier(i, { label })} />
                    <CheckboxInput id={`etype-id-upper-${i}`} label={t('entities.fieldUpperCase')} checked={field.upperCase} onChange={(upperCase) => setIdentifier(i, { upperCase })} />
                  </div>
                ))}
                <div>
                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    disabled={editing.identifiers.length >= 5}
                    onClick={() => setEditing({ ...editing, identifiers: [...editing.identifiers, { key: '', label: emptyL(), pattern: '', upperCase: true }] })}
                  >
                    <PlusIcon aria-hidden="true" />
                    {t('entities.addIdentifier')}
                  </Button>
                </div>
              </fieldset>

              <fieldset className="flex flex-col gap-3 rounded-lg border border-dashed p-3">
                <legend className="px-1 text-sm font-medium">{t('entities.roles')}</legend>
                <p className="text-xs text-muted-foreground">{t('entities.rolesHint')}</p>
                {editing.roles.map((role, i) => (
                  <div key={i} className="flex flex-col gap-3 rounded-md bg-muted/40 p-3">
                    <div className="grid gap-3 sm:grid-cols-[1fr_auto]">
                      <TextInput id={`etype-role-code-${i}`} label={t('entities.roleCode')} isRequired dir="ltr" value={role.code} onChange={(code) => setRole(i, { code: code.toLowerCase().replace(/[^a-z0-9-]/g, '-') })} />
                      <div className="flex items-end">
                        <Button
                          type="button"
                          variant="ghost"
                          size="sm"
                          className="text-destructive hover:text-destructive"
                          disabled={role.isOwner || editing.roles.length <= 1}
                          onClick={() => setEditing({ ...editing, roles: editing.roles.filter((_, j) => j !== i) })}
                        >
                          <TrashIcon aria-hidden="true" />
                          <span className="sr-only">{t('common.remove')}</span>
                        </Button>
                      </div>
                    </div>
                    <LField id={`etype-role-name-${i}`} label={t('entities.roleName')} isRequired showErrors={submitted} value={role.name} onChange={(name) => setRole(i, { name })} />
                    <div className="flex flex-wrap gap-6">
                      <CheckboxInput id={`etype-role-owner-${i}`} label={t('entities.roleOwner')} description={t('entities.roleOwnerHint')} checked={role.isOwner} onChange={(on) => on && setRole(i, { isOwner: true, canManageOthers: true })} />
                      <CheckboxInput id={`etype-role-manage-${i}`} label={t('entities.roleCanManage')} checked={role.canManageOthers || role.isOwner} isDisabled={role.isOwner} onChange={(canManageOthers) => setRole(i, { canManageOthers })} />
                      <CheckboxInput
                        id={`etype-role-self-${i}`}
                        label={t('entityReg.roleSelfRegister')}
                        description={t('entityReg.roleSelfRegisterHint')}
                        checked={!!role.canSelfRegister || role.isOwner}
                        isDisabled={role.isOwner}
                        onChange={(canSelfRegister) => setRole(i, { canSelfRegister })}
                      />
                    </div>
                    <TextInput
                      id={`etype-role-max-${i}`}
                      label={t('entityReg.roleMaxMonths')}
                      hint={t('entityReg.roleMaxMonthsHint')}
                      type="number"
                      dir="ltr"
                      value={role.maxAuthorizationMonths ? String(role.maxAuthorizationMonths) : ''}
                      onChange={(v) => setRole(i, { maxAuthorizationMonths: v.trim() ? Math.max(1, Math.round(Number(v))) : null })}
                    />
                  </div>
                ))}
                <div>
                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    disabled={editing.roles.length >= 10}
                    onClick={() => setEditing({ ...editing, roles: [...editing.roles, { code: '', name: emptyL(), isOwner: false, canManageOthers: false }] })}
                  >
                    <PlusIcon aria-hidden="true" />
                    {t('entities.addRole')}
                  </Button>
                </div>
              </fieldset>

              <TextAreaInput id="etype-schema" label={t('entities.profileSchema')} hint={t('entities.profileSchemaHint')} mono rows={10} dir="ltr" value={editing.profileSchema} error={submitted ? schemaError : undefined} onChange={(profileSchema) => setEditing({ ...editing, profileSchema })} />
              <TextAreaInput id="etype-ui" label={t('entities.profileUiSchema')} hint={t('entities.profileUiSchemaHint')} mono rows={4} dir="ltr" value={editing.profileUiSchema} error={submitted ? uiSchemaError : undefined} onChange={(profileUiSchema) => setEditing({ ...editing, profileUiSchema })} />

              <ServerCombobox<AdminServiceSummary>
                id="etype-registration-service"
                label={t('entityReg.serviceCode')}
                hint={t('entityReg.serviceCodeHint')}
                value={editing.registrationServiceCode || null}
                onChange={(v) => setEditing({ ...editing, registrationServiceCode: v ?? '' })}
                fetcher={servicesFetcher}
                valueOf={(x) => x.code}
                labelOf={(x) => l(x.name) || x.code}
                detailOf={(x) => x.code}
                allowClear
              />
              <ServerCombobox<LookupConnector>
                id="etype-lookup"
                label={t('entityConn.lookupSource')}
                hint={t('entityConn.lookupConnectorHint')}
                value={editing.lookupConnectorCode || null}
                onChange={(v) => setEditing({ ...editing, lookupConnectorCode: v ?? '' })}
                fetcher={registryAdminApi.connectorsPage}
                valueOf={(c) => c.code}
                labelOf={(c) => `${l(c.name) || c.code}${c.isActive ? '' : ` (${t('entityConn.inactive')})`}`}
                detailOf={(c) => c.code}
                placeholder={t('entityConn.noLookup')}
                allowClear
              />
              <CheckboxInput id="etype-verify" label={t('entities.requiresVerification')} description={t('entities.requiresVerificationHint')} checked={editing.requiresVerification} onChange={(requiresVerification) => setEditing({ ...editing, requiresVerification })} />
              <CheckboxInput id="etype-active" label={t('registry.typeActive')} description={t('entities.typeActiveHint')} checked={editing.isActive} onChange={(isActive) => setEditing({ ...editing, isActive })} />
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
