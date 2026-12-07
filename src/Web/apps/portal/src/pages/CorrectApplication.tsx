import { AegovBreadcrumbs, AegovBreadcrumbsItem, AegovButton, AegovCallout, AegovLink } from '@aegov/designsystem-react'
import { ApiError, ProblemAlert, applicationsApi, formParts, isEntityRegistrationData, problemToErrorSchema, useAsync, useLocale, useToast, type ApplicationDetail, type EntityRegistrationData, usePageTitle, localePath } from '@dsp/shared'
import { RulesNotMet, useSubmissionRules } from '../components/RulesNotMet'
import { PageHeader, Panel, SchemaForm, SkeletonDetail, UploadIcon, type RJSFSchema, type UiSchema } from '@dsp/ui'
import { useState } from 'react'
import { useNavigate, useParams } from 'react-router'
import { DocumentUploads } from '../components/DocumentUploads'
import { EntityRegistrationForm } from '../components/EntityRegistrationForm'
import { fromRegistrationData, lockedRegistrationFields, toRegistrationData } from '../lib/entityRegistration'
import { allDocuments, type PickedDocuments } from '../lib/documents'
import { uploadDocuments } from '../lib/uploadDocuments'
import { LoadProblem } from '../components/LoadProblem'
import { allEntityTypes } from '../lib/accountLists'

/** What the officer asked for: their reasons, note and, when limited, the parts that can change. */
function CorrectionCallout({ app }: { app: ApplicationDetail }) {
  const { t, l, lang } = useLocale()
  const reasons = app.actionRequired?.reasons ?? []
  const scope = app.actionRequired?.fields ?? []
  const note = app.actionRequired?.note
  if (!note && !reasons.length && !scope.length) return null
  const titles = formParts(app.form.schema, lang, (k) => t(`formParts.${k}`, { defaultValue: '' }) || undefined)
    .filter((p) => scope.includes(p.key))
    .map((p) => p.title)
  return (
    <AegovCallout variant="warning" className="mb-6 block">
      <p className="font-semibold">{t('details.correctionRequired')}</p>
      {reasons.length > 0 && (
        <ul className="list-disc ps-5">
          {reasons.map((x) => (
            <li key={x.code}>{l(x.label)}</li>
          ))}
        </ul>
      )}
      {note && <p className={reasons.length ? 'mt-2' : undefined}>{note}</p>}
      {scope.length > 0 && (
        <p className="mt-2">
          <span className="font-semibold">{t('details.partsToCorrect')}</span> {titles.join(t('common.listSeparator', { defaultValue: ', ' }))}. {t('details.onlyTheseParts')}
        </p>
      )}
    </AegovCallout>
  )
}

function CorrectForm({ app }: { app: ApplicationDetail }) {
  const { t, lang, defaultLanguage } = useLocale()
  const navigate = useNavigate()
  const toast = useToast()
  const [data, setData] = useState<Record<string, unknown>>(app.data ?? {})
  const [files, setFiles] = useState<PickedDocuments>({})
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<unknown>()
  const documents = allDocuments(app.documentGroups)
  const rules = useSubmissionRules(app.form.rules)
  // Only the parts the officer returned can change (the server refuses the rest); none listed = the whole form.
  const scope = app.actionRequired?.fields ?? []
  const parts = formParts(app.form.schema, lang)
  const uiSchema = { ...((app.form.uiSchema as UiSchema | undefined) ?? {}) } as UiSchema
  if (scope.length)
    for (const p of parts)
      if (!scope.includes(p.key)) uiSchema[p.key] = { ...((uiSchema[p.key] as UiSchema | undefined) ?? {}), 'ui:readonly': true }

  const submit = async (formData: Record<string, unknown>) => {
    setError(undefined)
    if (!rules.check(formData)) {
      window.scrollTo({ top: 0, behavior: 'smooth' })
      return
    }
    setBusy(true)
    try {
      await applicationsApi.resubmit(app.id, formData)
      const { failed, lastError } = await uploadDocuments(app.id, documents, files)
      if (failed.length) {
        setError(lastError)
        setBusy(false)
        return
      }
      toast.success(t('correct.resubmitted', { ref: app.referenceNumber }))
      navigate(`/applications/${app.id}`, { replace: true })
    } catch (err) {
      if (!rules.fromError(err)) setError(err)
      setBusy(false)
      window.scrollTo({ top: 0, behavior: 'smooth' })
    }
  }

  return (
    <>
      <CorrectionCallout app={app} />
      <RulesNotMet messages={rules.problem.messages} />
      <ProblemAlert error={error} hideFieldErrors={error instanceof ApiError && !!error.problem.errors} />
      <SchemaForm
        schema={app.form.schema as RJSFSchema}
        uiSchema={uiSchema}
        fallbackLanguage={defaultLanguage}
        formData={data}
        onChange={(e) => {
          const next = (e.formData ?? {}) as Record<string, unknown>
          setData(next)
          rules.recheck(next)
        }}
        extraErrors={(rules.failed.length ? rules.problem.errorSchema : problemToErrorSchema(error)) as never}
        disabled={busy}
        onSubmit={(formData) => void submit(formData)}
      >
        {documents.length > 0 && (
          <Panel title={t('apply.additionalDocuments')} id="correct-documents" icon={UploadIcon}>
            <DocumentUploads groups={app.documentGroups ?? []} value={files} allOptional isDisabled={busy} onChange={(code, f) => setFiles((p) => ({ ...p, [code]: f }))} />
          </Panel>
        )}
        <div className="flex flex-wrap gap-3">
          <AegovButton type="submit" size="lg" isLoading={busy}>
            {t('apply.resubmit')}
          </AegovButton>
          <AegovLink href={localePath(`/applications/${app.id}`)} appearance="outline" variant="neutral-max" size="lg">
            {t('common.cancel')}
          </AegovLink>
        </div>
      </SchemaForm>
    </>
  )
}

/** Corrections of an entity registration reuse the registration form, prefilled with what was submitted. */
function CorrectRegistration({ app, data }: { app: ApplicationDetail; data: EntityRegistrationData }) {
  const { t } = useLocale()
  const navigate = useNavigate()
  const toast = useToast()
  const types = useAsync((signal) => allEntityTypes(signal), 'registry:entity-types')
  const type = types.data?.find((x) => x.code === data.entity.typeCode)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<unknown>()

  return (
    <>
      <CorrectionCallout app={app} />
      <ProblemAlert error={types.error} />
      {type && (
        <EntityRegistrationForm
          type={type}
          documentGroups={app.documentGroups ?? []}
          initial={fromRegistrationData(data)}
          documentsOptional
          readOnlyFields={lockedRegistrationFields(app.actionRequired?.fields)}
          busy={busy}
          error={error}
          submitLabel={t('apply.resubmit')}
          actions={
            <AegovLink href={localePath(`/applications/${app.id}`)} appearance="outline" variant="neutral-max" size="lg">
              {t('common.cancel')}
            </AegovLink>
          }
          onSubmit={async (d, files) => {
            setBusy(true)
            setError(undefined)
            try {
              await applicationsApi.resubmit(app.id, toRegistrationData(type, d) as unknown as Record<string, unknown>)
              const { failed, lastError } = await uploadDocuments(app.id, allDocuments(app.documentGroups), files)
              if (failed.length) {
                setError(lastError)
                setBusy(false)
                return
              }
              toast.success(t('correct.resubmitted', { ref: app.referenceNumber }))
              navigate(`/applications/${app.id}`, { replace: true })
            } catch (err) {
              setError(err)
              setBusy(false)
              window.scrollTo({ top: 0, behavior: 'smooth' })
            }
          }}
        />
      )}
    </>
  )
}

export default function CorrectApplication() {
  const { id = '' } = useParams()
  const { t } = useLocale()
  const { data: app, error, loading, reload } = useAsync((signal) => applicationsApi.get(id, signal), id)
  usePageTitle(app ? t('apply.correctTitle', { ref: app.referenceNumber }) : undefined)
  return (
    <main id="main-content" className="aegov-container pt-4 pb-16">
      <AegovBreadcrumbs key={app?.id ?? '-'} separator="chevron">
        <AegovBreadcrumbsItem href={localePath('/applications')}>{t('nav.myApplications')}</AegovBreadcrumbsItem>
        {app && <AegovBreadcrumbsItem href={localePath(`/applications/${app.id}`)}>{app.referenceNumber}</AegovBreadcrumbsItem>}
      </AegovBreadcrumbs>
      {loading && !app && <SkeletonDetail facts={0} />}
      <LoadProblem error={error} reload={reload} notFoundTitle={t('details.notFoundTitle')} backHref={'/applications'} backLabel={t('nav.myApplications')} />
      {app && (
        <div className="mt-6 max-w-3xl">
          <PageHeader title={t('apply.correctTitle', { ref: app.referenceNumber })} lead={t('apply.correctLead')} />
          {app.status === 'ReturnedForCorrection' ? (
            isEntityRegistrationData(app.data) ? <CorrectRegistration app={app} data={app.data} /> : <CorrectForm app={app} />
          ) : (
            <AegovCallout variant="info" className="block">
              <p>{t(`status.${app.status}`)}</p>
              <div slot="actions">
                <AegovLink href={localePath(`/applications/${app.id}`)}>{t('apply.goToApplication')}</AegovLink>
              </div>
            </AegovCallout>
          )}
        </div>
      )}
    </main>
  )
}
