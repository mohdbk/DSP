import { AegovButton, AegovCallout, AegovModal } from '@aegov/designsystem-react'
import { ApiError, ProblemAlert, problemToErrorSchema, registryApi, useAsync, useLocale, useServerList, type EntitySummary, type EntityType, type RegistryEntity, localePath } from '@dsp/shared'
import { BuildingsIcon, EmptyState, LinkCard, Loadable, PageContainer, PageHeader, PlusIcon, RefreshIcon, SchemaForm, Surface, cn, useEnterOnce } from '@dsp/ui'
import { useMemo, useState } from 'react'
import { useNavigate } from 'react-router'
import { EntityLookup } from '../components/EntityLookup'
import { entityForm, mergeLookup, type EntityFormData } from '../lib/entityForms'
import { EntityStatusBadge } from '../lib/registry'
import { FacetFilter, ListPagination, ListSearch, ListSort, ListStatus } from '../components/ListControls'
import { LoadProblem } from '../components/LoadProblem'
import { accountLists, allEntityTypes } from '../lib/accountLists'
import { useLiveList } from '../lib/useLiveList'
import { bilingual } from '../lib/registryFormat'

/**
 * Registers an entity of the chosen type with the form its type defines; types that need it stay pending until verified.
 * Types with a registration service are registered through a reviewed request instead (RegisterEntityPage).
 */
function RegisterEntity({ types, onDone, onCancel }: { types: EntityType[]; onDone: (entity: RegistryEntity) => void; onCancel: () => void }) {
  const { t, l, defaultLanguage } = useLocale()
  const navigate = useNavigate()
  // Types registered through a reviewed request open their own page; only direct types are registered in this dialog.
  const [typeCode, setTypeCode] = useState(types.length === 1 && !types[0].registrationServiceCode ? types[0].code : '')
  const type = types.find((x) => x.code === typeCode)
  const [data, setData] = useState<EntityFormData>({})
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<unknown>()
  const form = useMemo(() => (type ? entityForm(type, t, 'register') : undefined), [type, t])

  const submit = async (d: EntityFormData) => {
    if (!type) return
    setBusy(true)
    setError(undefined)
    try {
      onDone(await registryApi.register({ typeCode: type.code, identifiers: d.identifiers ?? {}, name: bilingual(d.nameEn, d.nameAr), profile: d.profile }))
    } catch (err) {
      setError(err)
    } finally {
      setBusy(false)
    }
  }

  if (!type) {
    return (
      <div className="flex flex-col gap-5">
        <h2 className="text-xl font-bold text-aeblack-800">{t('entitiesX.chooseType')}</h2>
        <ul className="grid grid-cols-1 gap-3 sm:grid-cols-2">
          {types.map((x) => (
            <li key={x.code} className="min-w-0">
              <LinkCard
                size="sm"
                icon={BuildingsIcon}
                title={l(x.name)}
                onClick={() => {
                  if (x.registrationServiceCode) {
                    navigate(`/entities/register/${x.code}`)
                    return
                  }
                  setTypeCode(x.code)
                  setData({})
                }}
              >
                {x.description && <span className="text-sm">{l(x.description)}</span>}
              </LinkCard>
            </li>
          ))}
        </ul>
        <div className="flex justify-end">
          <AegovButton appearance="outline" variant="neutral-max" onAegovButtonClick={onCancel}>
            {t('common.cancel')}
          </AegovButton>
        </div>
      </div>
    )
  }

  return (
    <div className="flex flex-col gap-5">
      <h2 className="text-xl font-bold text-aeblack-800">{t('entitiesX.registerTypeTitle', { type: l(type.name) })}</h2>
      <p className="text-aeblack-600">{type.requiresVerification ? t('entitiesX.registerIntroVerified') : t('entitiesX.registerIntro')}</p>
      <ProblemAlert error={error} hideFieldErrors={error instanceof ApiError && !!error.problem.errors} />
      <EntityLookup type={type} identifiers={data.identifiers} disabled={busy} onFound={(result) => setData((d) => mergeLookup(d, result))} />
      <SchemaForm
        schema={form!.schema}
        uiSchema={form!.uiSchema}
        fallbackLanguage={defaultLanguage}
        formData={data}
        onChange={(e) => setData((e.formData ?? {}) as EntityFormData)}
        extraErrors={problemToErrorSchema(error) as never}
        disabled={busy}
        omitExtraData
        onSubmit={(d) => void submit(d as EntityFormData)}
      >
        <div className="flex flex-wrap justify-end gap-3">
          {types.length > 1 && (
            <AegovButton className="gold-text" appearance="link" onAegovButtonClick={() => setTypeCode('')}>
              {t('entitiesX.changeType')}
            </AegovButton>
          )}
          <AegovButton className="gold-text" appearance="outline" onAegovButtonClick={onCancel}>
            {t('common.cancel')}
          </AegovButton>
          <AegovButton type="submit" isLoading={busy}>
            {t('entitiesX.registerSubmit')}
          </AegovButton>
        </div>
      </SchemaForm>
    </div>
  )
}

export default function MyEntities() {
  const { t, l, formatDateTime } = useLocale()
  const navigate = useNavigate()
  const list = useServerList<EntitySummary>((q, signal) => accountLists.entities(q, signal), {
    defaults: { sort: ['name'], pageSize: 20, facets: ['type', 'status'] },
  })
  const { data: page, error, loading, reload } = list
  const types = useAsync((signal) => allEntityTypes(signal), 'registry:entity-types')
  const [registering, setRegistering] = useState(false)
  const pendingFirst = loading && !page
  // Cards enter with the first results only; later searches, filters and pages show at once.
  const enterOnce = useEnterOnce(!pendingFirst)
  const rows = page?.items ?? []
  const data = page ? rows : undefined
  const canRegister = (types.data?.length ?? 0) > 0
  const updated = useLiveList(reload, loading)
  const filtered = !!list.query.q || Object.keys(list.query.filters).length > 0
  const typeNames = new Map((types.data ?? []).map((ty) => [ty.code, l(ty.name)]))
  const statusLabel = (s: string) => t(`registryX.orgStatus.${s}`, { defaultValue: s })
  const typeOptions = (page?.facets?.type ?? []).map((f) => ({ value: f.value, label: typeNames.get(f.value) ?? f.value }))
  const statusOptions = (page?.facets?.status ?? []).map((f) => ({ value: f.value, label: statusLabel(f.value) }))

  return (
    <PageContainer as="main" id="main-content" className="pt-8 pb-16">
      <PageHeader
        title={t('entitiesX.title')}
        lead={t('entitiesX.intro')}
        actions={
          canRegister &&
          !(page && page.totalCount === 0 && !filtered) && (
            <AegovButton onAegovButtonClick={() => setRegistering(true)}>
              <PlusIcon className="size-5" />
              {t('entitiesX.registerAction')}
            </AegovButton>
          )
        }
      />
      {pendingFirst && (
        <p role="status" className="sr-only">
          {t('common.loading')}
        </p>
      )}
      <LoadProblem error={error} reload={reload} notFoundTitle={t('entitiesX.title')} backHref="/" backLabel={t('common.goHome')} />

      {page && (page.totalCount > 0 || filtered) && (
        <>
          <div className="mb-6">
            <Surface className="flex flex-col gap-5">
            <div className="flex flex-wrap items-end gap-4">
              <ListSearch list={list} id="entities-search" label={t('entitiesX.search')} />
              <ListSort
                list={list}
                id="entities-sort"
                options={[
                  { value: 'name', label: t('catalogue.sortName') },
                  { value: 'type,name', label: t('entitiesX.sortType') },
                  { value: '-updatedAt', label: t('lists.recentlyUpdated') },
                ]}
              />
            </div>
            {(typeOptions.length > 1 || statusOptions.length > 1) && (
              <div className="grid grid-cols-1 gap-5 lg:grid-cols-2">
                {typeOptions.length > 1 && <FacetFilter list={list} field="type" label={t('registryX.typeFilter')} options={typeOptions} />}
                {statusOptions.length > 1 && <FacetFilter list={list} field="status" label={t('registryX.statusFilter')} options={statusOptions} />}
              </div>
            )}
            </Surface>
          </div>
          <div className="mb-4">
            <ListStatus
              list={list}
              labelFor={(field, value) => (field === 'status' ? statusLabel(value) : field === 'type' ? (typeNames.get(value) ?? value) : value)}
              extra={
                <p className="flex items-center gap-2 text-sm text-aeblack-500">
                  {updated}
                  <AegovButton appearance="link" variant="neutral-max" size="sm" isLoading={loading && !!page} onAegovButtonClick={reload}>
                    <RefreshIcon className="size-4" />
                    {t('common.refresh')}
                  </AegovButton>
                </p>
              }
            />
          </div>
          {page.totalCount === 0 && (
            <EmptyState icon={<BuildingsIcon weight="duotone" className="size-9" />} title={t('lists.noMatches')}>
              {t('lists.noMatchesHint')}
            </EmptyState>
          )}
        </>
      )}

      {data && page?.totalCount === 0 && !filtered && (
        <EmptyState
          icon={<BuildingsIcon weight="duotone" className="size-9" />}
          title={t('entitiesX.empty')}
          actions={canRegister ? <AegovButton onAegovButtonClick={() => setRegistering(true)}>{t('entitiesX.registerAction')}</AegovButton> : undefined}
        >
          {t('entitiesX.emptyHint')}
        </EmptyState>
      )}

      <Loadable loading={pendingFirst}>
        <ul className={cn('stagger-children transition-opacity duration-200 grid grid-cols-1 gap-4 md:grid-cols-2', enterOnce, loading && !pendingFirst && 'opacity-60')}>
          {rows.map((e) => (
            <li key={e.id} className="min-w-0">
              <LinkCard
                href={localePath(`/entities/${e.id}`)}
                icon={BuildingsIcon}
                level={2}
                title={l(e.name)}
                meta={
                  <>
                    {t('applications.updated')}: {formatDateTime(e.updatedAt)}
                  </>
                }
              >
                <span className="flex flex-col gap-2">
                  <span className="text-sm text-aeblack-500">{l(e.typeName)}</span>
                  <span className="text-sm text-aeblack-500" dir="ltr">
                    {Object.values(e.identifiers).join(' · ')}
                  </span>
                  <span className="flex flex-wrap items-center gap-2">
                    <EntityStatusBadge status={e.status} />
                    {e.myRoleName && <span className="text-sm text-aeblack-600">{l(e.myRoleName)}</span>}
                  </span>
                </span>
              </LinkCard>
            </li>
          ))}
        </ul>
      </Loadable>
      <ListPagination list={list} />

      {rows.some((e) => e.status === 'PendingVerification') && (
        <AegovCallout variant="info" className="mt-8 block">
          {t('entitiesX.pendingNote')}
        </AegovCallout>
      )}

      <AegovModal isOpen={registering} label={t('entitiesX.registerAction')} size="lg" onAegovModalClose={() => setRegistering(false)}>
        {registering && types.data && (
          <RegisterEntity
            types={types.data}
            onCancel={() => setRegistering(false)}
            onDone={(entity) => {
              setRegistering(false)
              navigate(`/entities/${entity.id}`)
            }}
          />
        )}
      </AegovModal>
    </PageContainer>
  )
}
