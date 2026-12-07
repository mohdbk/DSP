import { AegovBreadcrumbs, AegovBreadcrumbsItem, AegovButton, AegovCallout, AegovLink, AegovModal } from '@aegov/designsystem-react'
import {
  ApiError,
  ProblemAlert,
  problemToErrorSchema,
  registryApi,
  useAsync,
  useLocale,
  useToast,
  type EntityType,
  type RegistryEntity,
  type Representative, usePageTitle, localePath } from '@dsp/shared'
import {
  TransferIcon,
  BuildingsIcon,
  CalendarIcon,
  DataTable,
  DescriptionList,
  EditIcon,
  Fact,
  FactGrid,
  InfoIcon,
  PageContainer,
  Panel,
  PlusIcon,
  SchemaForm,
  SealCheckIcon,
  SkeletonDetail,
  TBody,
  THead,
  Td,
  Th,
  TrashIcon,
  Tr,
  UsersIcon,
  type RJSFSchema,
  type UiSchema,
} from '@dsp/ui'
import { useMemo, useState } from 'react'
import { useNavigate, useParams } from 'react-router'
import { useServiceCategories } from '../lib/categories'
import { entityForm, entityFormData, profileFieldTitle, profileValue, type EntityFormData } from '../lib/entityForms'
import { useResolvedType } from '../lib/useResolvedType'
import { EntityStatusBadge } from '../lib/registry'
import { bilingual, humanizeKey, useDataValue } from '../lib/registryFormat'
import { LoadProblem } from '../components/LoadProblem'
import { allEntityTypes } from '../lib/accountLists'

interface RepresentativeData {
  emiratesId?: string
  nameEn?: string
  nameAr?: string
  roleCode?: string
  canManageOthers?: boolean
  allowedCategories?: string[]
  validUntil?: string
}

function useSubmit<T>(submitFn: (d: T) => Promise<RegistryEntity>, onDone: (e: RegistryEntity) => void) {
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<unknown>()
  const submit = async (d: T) => {
    setBusy(true)
    setError(undefined)
    try {
      onDone(await submitFn(d))
    } catch (err) {
      setError(err)
    } finally {
      setBusy(false)
    }
  }
  return { busy, error, submit }
}

/** 784-YYYY-NNNNNNN-C, with or without dashes. */
const EMIRATES_ID = '^784-?[0-9]{4}-?[0-9]{7}-?[0-9]$'

/** Leave the entity instead of keeping a role (a value no role code can take). */
const LEAVE = '-'

interface TransferData {
  emiratesId?: string
  nameEn?: string
  nameAr?: string
  previousOwnerRole?: string
}

/**
 * The owner hands the entity to someone else, found by Emirates ID, and chooses what happens to them: keep one of the
 * other roles, or leave. The registry promotes the person if they already represent the entity.
 */
function TransferOwnership({ entity, type, onDone, onCancel }: { entity: RegistryEntity; type: EntityType; onDone: (e: RegistryEntity, left: boolean) => void; onCancel: () => void }) {
  const { t, l, defaultLanguage } = useLocale()
  const keepRoles = type.roles.filter((r) => !r.isOwner)
  const [data, setData] = useState<TransferData>({ previousOwnerRole: (keepRoles.find((r) => r.canManageOthers) ?? keepRoles[0])?.code ?? LEAVE })
  const schema = useMemo<RJSFSchema>(
    () => ({
      type: 'object',
      required: ['emiratesId', 'nameEn', 'nameAr', 'previousOwnerRole'],
      properties: {
        emiratesId: { type: 'string', pattern: EMIRATES_ID },
        nameEn: { type: 'string', minLength: 2, maxLength: 200 },
        nameAr: { type: 'string', minLength: 2, maxLength: 200 },
        previousOwnerRole: { type: 'string', enum: [...keepRoles.map((r) => r.code), LEAVE] },
      },
    }),
    [keepRoles],
  )
  const uiSchema = useMemo<UiSchema>(
    () => ({
      emiratesId: { 'ui:title': t('repsX.newOwnerEmiratesId'), 'ui:help': t('repsX.newOwnerEmiratesIdHelp'), 'ui:widget': 'emiratesId' },
      nameEn: { 'ui:title': t('registryX.repNameEn') },
      nameAr: { 'ui:title': t('registryX.repNameAr') },
      previousOwnerRole: {
        'ui:title': t('repsX.afterTransfer'),
        'ui:widget': 'radio',
        'ui:enumNames': [...keepRoles.map((r) => t('repsX.keepRole', { role: l(r.name) })), t('repsX.leave')],
      },
    }),
    [t, l, keepRoles],
  )
  const { busy, error, submit } = useSubmit<TransferData>(
    (d) =>
      registryApi.transferOwnership(entity.id, {
        emiratesId: (d.emiratesId ?? '').trim(),
        name: bilingual(d.nameEn, d.nameAr),
        previousOwnerRole: !d.previousOwnerRole || d.previousOwnerRole === LEAVE ? null : d.previousOwnerRole,
      }),
    (e) => onDone(e, data.previousOwnerRole === LEAVE),
  )
  return (
    <div className="flex flex-col gap-5">
      <h2 className="text-lg font-bold text-aeblack-800">{t('repsX.transferTitle')}</h2>
      <AegovCallout variant="warning" className="block">
        {t('repsX.transferWarning', { name: l(entity.name) })}
      </AegovCallout>
      <ProblemAlert error={error} hideFieldErrors={error instanceof ApiError && !!error.problem.errors} />
      <SchemaForm
        schema={schema}
        uiSchema={uiSchema}
        fallbackLanguage={defaultLanguage}
        formData={data}
        onChange={(e) => setData((e.formData ?? {}) as TransferData)}
        extraErrors={problemToErrorSchema(error) as never}
        disabled={busy}
        onSubmit={(d) => void submit(d as TransferData)}
      >
        <FormActions busy={busy} submitLabel={t('repsX.transfer')} onCancel={onCancel} />
      </SchemaForm>
    </div>
  )
}

function FormActions({ busy, submitLabel, onCancel }: { busy: boolean; submitLabel: string; onCancel: () => void }) {
  const { t } = useLocale()
  return (
    <div className="flex flex-wrap justify-end gap-3">
      <AegovButton appearance="outline" variant="primary" onAegovButtonClick={onCancel}>
        {t('common.cancel')}
      </AegovButton>
      <AegovButton type="submit" isLoading={busy}>
        {submitLabel}
      </AegovButton>
    </div>
  )
}

/** Adds a representative in one of the roles the entity's type defines. */
function AddRepresentative({ entity, type, onDone, onCancel }: { entity: RegistryEntity; type: EntityType; onDone: (e: RegistryEntity) => void; onCancel: () => void }) {
  const { t, l, defaultLanguage } = useLocale()
  const { categories } = useServiceCategories()
  const defaultRole = type.roles.find((r) => !r.isOwner && !r.canManageOthers) ?? type.roles.find((r) => !r.isOwner) ?? type.roles[0]
  const [data, setData] = useState<RepresentativeData>({ roleCode: defaultRole?.code, canManageOthers: false })
  const schema = useMemo<RJSFSchema>(
    () => ({
      type: 'object',
      required: ['emiratesId', 'nameEn', 'nameAr', 'roleCode'],
      properties: {
        emiratesId: { type: 'string', pattern: EMIRATES_ID },
        nameEn: { type: 'string', minLength: 2, maxLength: 200 },
        nameAr: { type: 'string', minLength: 2, maxLength: 200 },
        roleCode: { type: 'string', enum: type.roles.map((r) => r.code) },
        canManageOthers: { type: 'boolean' },
        ...(categories.length > 0
          ? { allowedCategories: { type: 'array', uniqueItems: true, items: { type: 'string', oneOf: categories.map((c) => ({ const: c.slug, title: l(c.name) })) } } }
          : {}),
        validUntil: { type: 'string', format: 'date' },
      },
    }),
    [type, categories, l],
  )
  const uiSchema = useMemo<UiSchema>(
    () => ({
      emiratesId: { 'ui:title': t('repsX.emiratesId'), 'ui:help': t('repsX.emiratesIdHelp'), 'ui:widget': 'emiratesId' },
      nameEn: { 'ui:title': t('registryX.repNameEn') },
      nameAr: { 'ui:title': t('registryX.repNameAr') },
      roleCode: { 'ui:title': t('entitiesX.role'), 'ui:widget': 'radio', 'ui:enumNames': type.roles.map((r) => l(r.name)) },
      canManageOthers: { 'ui:title': t('registryX.repCanManage') },
      allowedCategories: { 'ui:title': t('entityCatX.repCategories'), 'ui:help': t('entityCatX.repCategoriesHelp'), 'ui:widget': 'checkboxes' },
      validUntil: { 'ui:title': t('registryX.repValidUntil'), 'ui:help': t('registryX.repValidUntilHelp') },
    }),
    [t, l, type],
  )
  const { busy, error, submit } = useSubmit<RepresentativeData>(
    (d) =>
      registryApi.addRepresentative(entity.id, {
        emiratesId: (d.emiratesId ?? '').trim(),
        name: bilingual(d.nameEn, d.nameAr),
        roleCode: d.roleCode ?? defaultRole?.code ?? '',
        canManageOthers: !!d.canManageOthers,
        allowedCategories: d.allowedCategories ?? [],
        validUntil: d.validUntil ? `${d.validUntil}T23:59:59Z` : undefined,
      }),
    onDone,
  )
  return (
    <div className="flex flex-col gap-5">
      <h2 className="text-lg font-bold text-aeblack-800">{t('registryX.addRepTitle')}</h2>
      <ProblemAlert error={error} hideFieldErrors={error instanceof ApiError && !!error.problem.errors} />
      <SchemaForm
        schema={schema}
        uiSchema={uiSchema}
        fallbackLanguage={defaultLanguage}
        formData={data}
        onChange={(e) => setData((e.formData ?? {}) as RepresentativeData)}
        extraErrors={problemToErrorSchema(error) as never}
        disabled={busy}
        onSubmit={(d) => void submit(d as RepresentativeData)}
      >
        <FormActions busy={busy} submitLabel={t('registryX.addRep')} onCancel={onCancel} />
      </SchemaForm>
    </div>
  )
}

/** Edits the name and the profile with the form the entity's type defines (identifiers cannot change). */
function EditProfile({ entity, type, onDone, onCancel }: { entity: RegistryEntity; type: EntityType; onDone: (e: RegistryEntity) => void; onCancel: () => void }) {
  const { t, defaultLanguage } = useLocale()
  const [data, setData] = useState<EntityFormData>(() => entityFormData(entity))
  const form = useMemo(() => entityForm(type, t, 'profile'), [type, t])
  const { busy, error, submit } = useSubmit<EntityFormData>(
    (d) => registryApi.updateProfile(entity.id, { name: bilingual(d.nameEn, d.nameAr), profile: d.profile }),
    onDone,
  )
  return (
    <div className="flex flex-col gap-5">
      <h2 className="text-lg font-bold text-aeblack-800">{t('registryX.editProfileTitle')}</h2>
      <p className="text-aeblack-600">{t('registryX.editProfileIntro')}</p>
      <ProblemAlert error={error} hideFieldErrors={error instanceof ApiError && !!error.problem.errors} />
      <SchemaForm
        schema={form.schema}
        uiSchema={form.uiSchema}
        fallbackLanguage={defaultLanguage}
        formData={data}
        onChange={(e) => setData((e.formData ?? {}) as EntityFormData)}
        extraErrors={problemToErrorSchema(error) as never}
        disabled={busy}
        omitExtraData
        onSubmit={(d) => void submit(d as EntityFormData)}
      >
        <FormActions busy={busy} submitLabel={t('common.save')} onCancel={onCancel} />
      </SchemaForm>
    </div>
  )
}

export default function EntityDetail() {
  const { id = '' } = useParams()
  const { t, l, lang, formatDate, formatDateTime } = useLocale()
  const { describe: describeCategories } = useServiceCategories()
  const toast = useToast()
  const format = useDataValue()
  const { data: loaded, error, loading, reload } = useAsync((signal) => registryApi.entity(id, signal), `registry:entity:${id}`)
  usePageTitle(loaded ? l(loaded.name) : undefined)
  const types = useAsync((signal) => allEntityTypes(signal), 'registry:entity-types')
  const [updated, setUpdated] = useState<RegistryEntity>()
  const entity = updated?.id === id ? updated : loaded
  // Reference-list fields of the profile (e.g. legal form) are labelled from the back-office lists in the current language.
  const type = useResolvedType(types.data?.find((x) => x.code === entity?.typeCode), lang)
  const [dialog, setDialog] = useState<'rep' | 'profile' | 'transfer'>()
  const navigate = useNavigate()
  const [removing, setRemoving] = useState<Representative>()
  const [busy, setBusy] = useState(false)
  const [actionError, setActionError] = useState<unknown>()

  const done = (message: string) => (e: RegistryEntity) => {
    setUpdated(e)
    setDialog(undefined)
    toast.success(message)
  }

  const remove = async () => {
    if (!entity || !removing) return
    setBusy(true)
    setActionError(undefined)
    try {
      setUpdated(await registryApi.removeRepresentative(entity.id, removing.id))
      toast.success(t('registryX.repRemoved'))
      setRemoving(undefined)
    } catch (err) {
      setActionError(err)
    } finally {
      setBusy(false)
    }
  }

  const identifierLabel = (key: string) => {
    const field = type?.identifiers.find((f) => f.key === key)
    return field ? l(field.label) : humanizeKey(key)
  }

  return (
    <PageContainer as="main" id="main-content" className="pt-4 pb-16">
      <AegovBreadcrumbs key={entity?.id ?? '-'} separator="chevron">
        <AegovBreadcrumbsItem href={localePath('/')}>{t('nav.home')}</AegovBreadcrumbsItem>
        <AegovBreadcrumbsItem href={localePath('/entities')}>{t('entitiesX.title')}</AegovBreadcrumbsItem>
        {entity && <AegovBreadcrumbsItem>{l(entity.name)}</AegovBreadcrumbsItem>}
      </AegovBreadcrumbs>
      {loading && !entity && <SkeletonDetail />}
      <LoadProblem error={error} reload={reload} notFoundTitle={t('entitiesX.notFoundTitle')} backHref={'/entities'} backLabel={t('entitiesX.nav')} />
      <ProblemAlert error={actionError} />

      {entity && (
        <>
          <header className="enter mt-6 mb-6 flex flex-wrap items-end justify-between gap-6">
            <div className="min-w-0 max-w-3xl">
              <p className="flex flex-wrap items-center gap-x-3 gap-y-2 text-aeblack-600">
                <EntityStatusBadge status={entity.status} />
                <span>
                  {l(entity.typeName)} · <bdi dir="ltr" className="font-medium text-aeblack-800 tabular-nums">{Object.values(entity.identifiers).join(' · ')}</bdi>
                </span>
              </p>
              <h1 className="mt-3 text-h4 leading-tight font-bold tracking-tight text-balance text-aeblack-800 sm:text-h3">{l(entity.name)}</h1>
            </div>
            <AegovLink href={localePath('/licences')} appearance="outline" variant="primary" size="sm">
              <SealCheckIcon className="size-4" />
              {t('registryX.viewRecords')}
            </AegovLink>
          </header>

          <FactGrid>
            <Fact label={t('entitiesX.type')} icon={BuildingsIcon}>{l(entity.typeName)}</Fact>
            <Fact label={t('registryX.representatives')} icon={UsersIcon}>{entity.representatives.length}</Fact>
            <Fact label={t('applications.updated')} icon={CalendarIcon}>{formatDate(entity.updatedAt)}</Fact>
          </FactGrid>

          {entity.status === 'PendingVerification' && (
            <AegovCallout variant="info" className="mt-6 block">
              <p className="font-semibold">{t('registryX.pendingTitle')}</p>
              <p>{t('entitiesX.pendingNote')}</p>
            </AegovCallout>
          )}
          {(entity.status === 'Suspended' || entity.status === 'Closed') && (
            <AegovCallout variant="warning" className="mt-6 block">
              {t('entitiesX.inactiveNote')}
            </AegovCallout>
          )}

          <div className="stagger-children mt-6 grid grid-cols-1 gap-6 lg:grid-cols-3">
            <div className="flex min-w-0 flex-col gap-6 lg:col-span-2">
              <Panel
                title={t('registryX.representatives')}
                id="representatives"
                icon={UsersIcon}
                action={
                  entity.canManage && type ? (
                    <div className="flex flex-wrap gap-2">
                      {entity.isOwner && entity.status !== 'Closed' && (
                        <AegovButton appearance="outline" variant="primary" size="sm" onAegovButtonClick={() => setDialog('transfer')}>
                          <TransferIcon className="size-4" />
                          {t('repsX.transfer')}
                        </AegovButton>
                      )}
                      <AegovButton appearance="outline" variant="primary" size="sm" onAegovButtonClick={() => setDialog('rep')}>
                        <PlusIcon className="size-4" />
                        {t('registryX.addRep')}
                      </AegovButton>
                    </div>
                  ) : undefined
                }
              >
                <p className="mb-4 text-aeblack-600">{t('entitiesX.representativesIntro')}</p>
                <DataTable caption={t('registryX.representatives')} minWidth="sm">
                  <THead>
                    <Th>{t('registryX.repName')}</Th>
                    <Th>{t('entitiesX.role')}</Th>
                    <Th>{t('registryX.repServices')}</Th>
                    <Th>{t('registryX.repValidUntil')}</Th>
                    {entity.canManage && <Th>{t('applications.action')}</Th>}
                  </THead>
                  <TBody>
                    {entity.representatives.map((r) => (
                      <Tr key={r.id}>
                        <Th scope="row" className="font-normal">
                          <span className="font-semibold">{l(r.name)}</span>
                          {r.emiratesId && (
                            <bdi dir="ltr" className="block text-sm text-aeblack-500 tabular-nums">
                              {r.emiratesId}
                            </bdi>
                          )}
                          {!r.isActive && <span className="ms-2 text-sm text-aeblack-500">({t('registryX.repInactive')})</span>}
                          {r.isMain && <span className="ms-2 text-sm text-primary-700">{t('registryX.repMain')}</span>}
                        </Th>
                        <Td>
                          {l(r.roleName)}
                          {r.canManageOthers && <span className="block text-sm text-aeblack-500">{t('registryX.repCanManageShort')}</span>}
                        </Td>
                        <Td>{describeCategories(r.allowedCategories)}</Td>
                        <Td className="whitespace-nowrap">{r.validUntil ? formatDate(r.validUntil) : t('registryX.noEndDate')}</Td>
                        {entity.canManage && (
                          <Td>
                            {!r.isMain ? (
                              <AegovButton appearance="link" variant="danger" size="sm" onAegovButtonClick={() => setRemoving(r)}>
                                <TrashIcon className="size-4" />
                                {t('common.remove')}
                              </AegovButton>
                            ) : (
                              <span className="text-aeblack-500">{t('common.noValue')}</span>
                            )}
                          </Td>
                        )}
                      </Tr>
                    ))}
                  </TBody>
                </DataTable>
              </Panel>
            </div>

            <aside className="flex min-w-0 flex-col gap-6">
              <Panel
                title={t('entitiesX.profile')}
                id="profile"
                icon={InfoIcon}
                action={
                  entity.canManage && type ? (
                    <AegovButton appearance="outline" variant="primary" size="sm" onAegovButtonClick={() => setDialog('profile')}>
                      <EditIcon className="size-4" />
                      {t('common.edit')}
                    </AegovButton>
                  ) : undefined
                }
              >
                <DescriptionList
                  columns={1}
                  items={[
                    { term: t('entitiesX.type'), value: l(entity.typeName) },
                    ...Object.entries(entity.identifiers).map(([key, value]) => ({ term: identifierLabel(key), value: <span dir="ltr">{value}</span> })),
                    { term: t('registryX.nameEn'), value: entity.name.en ?? t('common.noValue') },
                    { term: t('registryX.nameAr'), value: entity.name.ar ?? t('common.noValue') },
                    ...Object.entries(entity.profile ?? {}).map(([key, value]) => ({ term: profileFieldTitle(type, key, lang) ?? humanizeKey(key), value: type ? profileValue(type, key, value, lang, { yes: t('entityCatX.yes'), no: t('entityCatX.no') }) : format(value) })),
                    ...(entity.verificationReference ? [{ term: t('entitiesX.verificationReference'), value: <span dir="ltr">{entity.verificationReference}</span> }] : []),
                    { term: t('registryX.profileVersion'), value: entity.version },
                    { term: t('applications.updated'), value: formatDateTime(entity.updatedAt) },
                  ]}
                />
              </Panel>
            </aside>
          </div>

          <AegovModal isOpen={!!dialog} label={dialog === 'rep' ? t('registryX.addRepTitle') : dialog === 'transfer' ? t('repsX.transferTitle') : t('registryX.editProfileTitle')} size="lg" onAegovModalClose={() => setDialog(undefined)}>
            {dialog === 'rep' && type && <AddRepresentative entity={entity} type={type} onCancel={() => setDialog(undefined)} onDone={done(t('registryX.repAdded'))} />}
            {dialog === 'transfer' && type && (
              <TransferOwnership
                entity={entity}
                type={type}
                onCancel={() => setDialog(undefined)}
                onDone={(e, left) => {
                  toast.success(t('repsX.transferred'))
                  setDialog(undefined)
                  // Someone who left no longer sees the entity: back to their list.
                  if (left) navigate('/entities')
                  else setUpdated(e)
                }}
              />
            )}
            {dialog === 'profile' && type && <EditProfile entity={entity} type={type} onCancel={() => setDialog(undefined)} onDone={done(t('registryX.profileSaved'))} />}
          </AegovModal>

          <AegovModal isOpen={!!removing} label={t('registryX.removeRepTitle')} size="sm" onAegovModalClose={() => setRemoving(undefined)}>
            <div className="flex flex-col gap-5">
              <h2 className="text-lg font-bold text-aeblack-800">{t('registryX.removeRepTitle')}</h2>
              <p className="text-aeblack-600">{t('entitiesX.removeRepText', { name: removing ? l(removing.name) : '' })}</p>
              <div className="flex flex-wrap justify-end gap-3">
                <AegovButton appearance="outline" variant="primary" onAegovButtonClick={() => setRemoving(undefined)}>
                  {t('common.cancel')}
                </AegovButton>
                <AegovButton variant="danger" isLoading={busy} onAegovButtonClick={() => void remove()}>
                  {t('common.remove')}
                </AegovButton>
              </div>
            </div>
          </AegovModal>
        </>
      )}
    </PageContainer>
  )
}
