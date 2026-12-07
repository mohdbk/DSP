import { AegovBreadcrumbs, AegovBreadcrumbsItem, AegovButton, AegovCallout, AegovLink, AegovModal } from '@aegov/designsystem-react'
import {
  ApiError,
  ApplicationDataView,
  ProblemAlert,
  applicationsApi,
  draftsApi,
  problemToErrorSchema,
  useAsync,
  useLocale,
  type ApplicationDraft,
  type CreateApplicationResponse,
  type PublishedService,
  type ServiceDocumentItem, usePageTitle, localePath } from '@dsp/shared'
import { ArrowEndIcon, ArrowStartIcon, ClockIcon, CoinsIcon, EditIcon, FileTextIcon, InlineEmpty, PageContainer, Panel, SchemaForm, SkeletonDetail, SuccessIcon, UploadIcon, WarningIcon, type RJSFSchema, type UiSchema } from '@dsp/ui'
import { useEffect, useRef, useState } from 'react'
import { useBlocker, useNavigate, useParams } from 'react-router'
import { useServiceFormat } from '../catalog/format'
import { catalog } from '../catalog/source'
import { ApplyingAs, type ApplyingAsValue } from '../components/ApplyingAs'
import { SubmitSuccess } from '../components/SubmitSuccess'
import { DocumentUploads } from '../components/DocumentUploads'
import { HandoffNote, StartServiceLink } from '../components/StartService'
import { allEntities } from '../lib/accountLists'
import { allDocuments, type PickedDocuments } from '../lib/documents'
import { uploadDocuments } from '../lib/uploadDocuments'
import { LoadProblem } from '../components/LoadProblem'
import { RulesNotMet, useSubmissionRules } from '../components/RulesNotMet'

type Phase = 'idle' | 'submitting' | 'uploading'
type Step = 'form' | 'review'
type DraftState = 'idle' | 'saving' | 'saved' | 'error'

const AUTOSAVE_MS = 1500

/**
 * Keeps the citizen's answers as a server-side draft (debounced), restores it on return and reports its state.
 * Attached files are not part of a draft: the browser cannot keep them between visits.
 */
function useDraft(serviceId: string, data: Record<string, unknown>, organizationId: string, enabled: boolean) {
  const [state, setState] = useState<DraftState>('idle')
  const [savedAt, setSavedAt] = useState<string>()
  const [restored, setRestored] = useState<ApplicationDraft | null>()
  const last = useRef('')

  useEffect(() => {
    const ctrl = new AbortController()
    draftsApi
      .get(serviceId, ctrl.signal)
      .then((d) => {
        setRestored(d)
        if (d) {
          last.current = JSON.stringify([d.data, d.onBehalfOfEntityId ?? ''])
          setSavedAt(d.updatedAt)
        }
      })
      .catch(() => setRestored(null))
    return () => ctrl.abort()
  }, [serviceId])

  const snapshot = JSON.stringify([data, organizationId])
  const dirty = restored !== undefined && snapshot !== last.current && Object.keys(data).length > 0
  useEffect(() => {
    if (!enabled || !dirty) return
    const timer = window.setTimeout(() => {
      setState('saving')
      draftsApi
        .save(serviceId, data, organizationId)
        .then((d) => {
          last.current = snapshot
          setSavedAt(d.updatedAt)
          setState('saved')
        })
        .catch(() => setState('error'))
    }, AUTOSAVE_MS)
    return () => window.clearTimeout(timer)
  }, [enabled, dirty, snapshot, serviceId, data, organizationId])

  const discard = async () => {
    await draftsApi.remove(serviceId).catch(() => undefined)
    last.current = ''
    setSavedAt(undefined)
    setState('idle')
  }
  return { state, savedAt, restored, dirty, discard }
}

function ApplyForm({ service, onDone }: { service: PublishedService; onDone: (app: CreateApplicationResponse) => void }) {
  const doc = service.document
  const form = doc.application.form!
  const { t, l, defaultLanguage, formatList, formatDateTime } = useLocale()
  const { fee } = useServiceFormat()
  const navigate = useNavigate()
  const [data, setData] = useState<Record<string, unknown>>({})
  const [files, setFiles] = useState<PickedDocuments>({})
  const [docErrors, setDocErrors] = useState<Record<string, string>>({})
  const [phase, setPhase] = useState<Phase>('idle')
  const [step, setStep] = useState<Step>('form')
  const [error, setError] = useState<unknown>()
  const [partial, setPartial] = useState<{ app: CreateApplicationResponse; failed: ServiceDocumentItem[] }>()
  const [applyingAs, setApplyingAs] = useState<ApplyingAsValue>({ organizationId: '', itemId: '' })
  const [submitted, setSubmitted] = useState(false)
  const documents = allDocuments(doc.documentGroups)
  const draft = useDraft(service.id, data, applyingAs.organizationId, !submitted)
  const orgs = useAsync((signal) => allEntities(signal).catch(() => []), 'apply:orgs')
  const reviewRef = useRef<HTMLHeadingElement>(null)
  const rules = useSubmissionRules(doc.application.rules)

  // Restore a saved draft once.
  const [restoredApplied, setRestoredApplied] = useState(false)
  useEffect(() => {
    if (restoredApplied || draft.restored === undefined) return
    setRestoredApplied(true)
    if (draft.restored) {
      setData(draft.restored.data)
      if (draft.restored.onBehalfOfEntityId) setApplyingAs({ organizationId: draft.restored.onBehalfOfEntityId, itemId: '' })
    }
  }, [draft.restored, restoredApplied])

  // Leaving with answers that are not yet saved: warn (in-app navigation and closing the tab).
  const unsaved = !submitted && (draft.dirty || draft.state === 'saving' || draft.state === 'error' || Object.values(files).some(Boolean))
  const blocker = useBlocker(({ currentLocation, nextLocation }) => unsaved && currentLocation.pathname !== nextLocation.pathname)
  useEffect(() => {
    if (!unsaved) return
    const onBeforeUnload = (e: BeforeUnloadEvent) => e.preventDefault()
    window.addEventListener('beforeunload', onBeforeUnload)
    return () => window.removeEventListener('beforeunload', onBeforeUnload)
  }, [unsaved])

  const toReview = (formData: Record<string, unknown>) => {
    const missing: Record<string, string> = {}
    for (const d of documents) if (d.mandatory && !files[d.code]) missing[d.code] = t('apply.documentRequired', { document: l(d.name) })
    setDocErrors(missing)
    setError(undefined)
    if (applyingAs.blockedReason) {
      setError(new Error(applyingAs.blockedReason))
      window.scrollTo({ top: 0, behavior: 'smooth' })
      return
    }
    if (!rules.check(formData)) {
      setData(formData)
      window.scrollTo({ top: 0, behavior: 'smooth' })
      return
    }
    if (Object.keys(missing).length) {
      setError(new Error(t('apply.missingDocuments')))
      document.getElementById(`doc-${Object.keys(missing)[0]}`)?.focus()
      return
    }
    setData(formData)
    setStep('review')
    window.scrollTo({ top: 0, behavior: 'smooth' })
    window.setTimeout(() => reviewRef.current?.focus(), 50)
  }

  const submit = async () => {
    setPhase('submitting')
    setError(undefined)
    let app: CreateApplicationResponse
    try {
      app = await applicationsApi.create(service.id, data, { organizationId: applyingAs.organizationId, registryItemId: applyingAs.itemId })
    } catch (err) {
      setPhase('idle')
      if (rules.fromError(err)) {
        // The service's terms are not met: their messages show beside the fields.
        setStep('form')
        window.scrollTo({ top: 0, behavior: 'smooth' })
        return
      }
      setError(err)
      // Field errors belong beside the fields: go back to the form.
      if (err instanceof ApiError && err.problem.errors) setStep('form')
      window.scrollTo({ top: 0, behavior: 'smooth' })
      return
    }
    setSubmitted(true)
    setPhase('uploading')
    const { failed, lastError } = await uploadDocuments(app.id, documents, files)
    setPhase('idle')
    if (failed.length) {
      setPartial({ app, failed })
      setError(lastError)
      return
    }
    onDone(app)
  }

  if (partial) {
    return (
      <>
        <AegovCallout variant="warning" className="block">
          <p className="font-semibold">{t('apply.uploadFailedTitle')}</p>
          <p>{t('apply.uploadFailedText', { ref: partial.app.referenceNumber, docs: formatList(partial.failed.map((d) => l(d.name))) })}</p>
          <div slot="actions">
            <AegovButton onAegovButtonClick={() => navigate(`/applications/${partial.app.id}`, { replace: true })}>{t('apply.goToApplication')}</AegovButton>
          </div>
        </AegovCallout>
        <ProblemAlert error={error} />
      </>
    )
  }

  const busy = phase !== 'idle'
  const applyingAsName = applyingAs.organizationId
    ? (() => {
        const o = (orgs.data ?? []).find((x) => x.id === applyingAs.organizationId)
        return o ? l(o.name) : t('apply.anEntity')
      })()
    : t('apply.myself')
  const attached = documents.filter((d) => files[d.code])

  const draftStatus = (
    <p className="flex min-h-6 items-center gap-2 text-sm text-aeblack-500" role="status" aria-live="polite">
      {draft.state === 'saving' && t('apply.draftSaving')}
      {draft.state === 'saved' && draft.savedAt && (
        <>
          <SuccessIcon className="size-4 text-success" />
          {t('apply.draftSaved', { time: formatDateTime(draft.savedAt) })}
        </>
      )}
      {draft.state === 'error' && (
        <>
          <WarningIcon className="size-4" />
          {t('apply.draftFailed')}
        </>
      )}
    </p>
  )

  return (
    <>
      {draft.restored && step === 'form' && (
        <AegovCallout variant="info" className="mb-6 block">
          <p className="font-semibold">{t('apply.draftRestoredTitle')}</p>
          <p>{t('apply.draftRestoredText', { time: formatDateTime(draft.restored.updatedAt) })}</p>
          <div slot="actions">
            <AegovButton
              appearance="outline"
              size="sm"
              onAegovButtonClick={() => {
                void draft.discard()
                setData({})
                setApplyingAs({ organizationId: '', itemId: '' })
              }}
            >
              {t('apply.startAgain')}
            </AegovButton>
          </div>
        </AegovCallout>
      )}
      <RulesNotMet messages={rules.problem.messages} />
      {/* Field errors on the form are shown beside the fields; those about who the application is for are not form fields. */}
      <ProblemAlert
        error={error}
        hideFieldErrors={error instanceof ApiError && !!error.problem.errors && !Object.keys(error.problem.errors).some((k) => /^(organizationId|registryItemId)$/i.test(k))}
      />

      {step === 'review' ? (
        <section aria-labelledby="review-h" className="flex flex-col gap-6">
          <div>
            <h2 id="review-h" ref={reviewRef} tabIndex={-1} className="text-xl font-bold text-aeblack-800 focus:outline-none">
              {t('apply.reviewTitle')}
            </h2>
            <p className="mt-2 text-lg text-aeblack-600">{t('apply.reviewLead')}</p>
          </div>
          <Panel title={t('apply.reviewApplyingAs')} id="review-applying-as" level={3}>
            <p className="text-aeblack-800">{applyingAsName}</p>
          </Panel>
          <Panel title={t('apply.reviewAnswers')} id="review-answers" level={3}>
            <ApplicationDataView form={form} data={data} />
          </Panel>
          {documents.length > 0 && (
            <Panel title={t('apply.documentsSection')} id="review-documents" level={3}>
              {attached.length === 0 ? (
                <InlineEmpty icon={FileTextIcon}>{t('apply.reviewNoDocuments')}</InlineEmpty>
              ) : (
                <ul className="flex flex-col gap-2">
                  {attached.map((d) => (
                    <li key={d.code} className="flex items-start gap-2.5 text-aeblack-600">
                      <FileTextIcon aria-hidden="true" className="mt-0.5 size-5 shrink-0 text-primary-700" />
                      <span>
                        <span className="font-medium text-aeblack-800">{l(d.name).split(/\r?\n/)[0]}</span>
                        <span className="block text-sm">{files[d.code]?.name}</span>
                      </span>
                    </li>
                  ))}
                </ul>
              )}
            </Panel>
          )}
          <Panel title={t('detail.fees')} id="review-fees" level={3}>
            <p className="text-lg font-bold text-aeblack-800 tabular-nums">{fee(doc.fees.summary)}</p>
            {doc.fees.summary.type !== 'none' && !!doc.fees.summary.amount && <p className="mt-1 text-sm text-aeblack-600">{t('apply.reviewFeeLater')}</p>}
          </Panel>
          <div className="flex flex-wrap gap-3">
            <AegovButton size="lg" isLoading={busy} onAegovButtonClick={() => void submit()}>
              {phase === 'submitting' ? t('apply.submitting') : phase === 'uploading' ? t('apply.uploading') : t('apply.submit')}
            </AegovButton>
            <AegovButton size="lg" appearance="outline" variant="neutral-max" isDisabled={busy} onAegovButtonClick={() => setStep('form')}>
              <EditIcon className="size-5" />
              {t('apply.changeAnswers')}
            </AegovButton>
          </div>
        </section>
      ) : (
        <>
          <ApplyingAs doc={doc} value={applyingAs} onChange={setApplyingAs} disabled={busy} />
          <SchemaForm
            schema={form.schema as RJSFSchema}
            uiSchema={form.uiSchema as UiSchema}
            fallbackLanguage={defaultLanguage}
            formData={data}
            onChange={(e) => {
              const next = (e.formData ?? {}) as Record<string, unknown>
              setData(next)
              rules.recheck(next)
            }}
            extraErrors={(rules.failed.length ? rules.problem.errorSchema : problemToErrorSchema(error)) as never}
            disabled={busy}
            onSubmit={(formData) => toReview(formData)}
          >
            {documents.length > 0 && (
              <Panel title={t('apply.documentsSection')} id="apply-documents" icon={UploadIcon}>
                <DocumentUploads
                  groups={doc.documentGroups ?? []}
                  value={files}
                  isDisabled={busy}
                  errors={docErrors}
                  onChange={(code, file) => {
                    setFiles((prev) => ({ ...prev, [code]: file }))
                    if (file) setDocErrors(({ [code]: _removed, ...rest }) => rest)
                  }}
                />
                <p className="mt-3 text-sm text-aeblack-500">{t('apply.filesNotInDraft')}</p>
              </Panel>
            )}
            {draftStatus}
            <div className="flex flex-wrap gap-3">
              <AegovButton type="submit" size="lg">
                {t('apply.continueToReview')}
                <ArrowEndIcon className="size-5" />
              </AegovButton>
              <AegovLink href={localePath(`/services/${doc.slug}`)} appearance="outline" variant="neutral-max" size="lg">
                <ArrowStartIcon className="size-5" />
                {t('common.back')}
              </AegovLink>
            </div>
          </SchemaForm>
        </>
      )}

      <AegovModal isOpen={blocker.state === 'blocked'} label={t('apply.leaveTitle')} size="sm" onAegovModalClose={() => blocker.reset?.()}>
        <div className="flex flex-col gap-5">
          <h2 className="text-lg font-bold text-aeblack-800">{t('apply.leaveTitle')}</h2>
          <p className="text-aeblack-600">{t('apply.leaveText')}</p>
          <div className="flex flex-wrap justify-end gap-3">
            <AegovButton appearance="outline" variant="neutral-max" onAegovButtonClick={() => blocker.proceed?.()}>
              {t('apply.leaveConfirm')}
            </AegovButton>
            <AegovButton onAegovButtonClick={() => blocker.reset?.()}>{t('apply.leaveStay')}</AegovButton>
          </div>
        </div>
      </AegovModal>
    </>
  )
}

/** Compact service summary beside the form (time, fee, documents). */
function ApplySummary({ service }: { service: PublishedService }) {
  const doc = service.document
  const { t, l } = useLocale()
  const { fee, time } = useServiceFormat()
  const docCount = allDocuments(doc.documentGroups).length
  const tm = time(doc.processingTime)
  const rows = [
    ...(tm ? [{ key: 'time', Icon: ClockIcon, label: t('detail.processingTime'), value: tm }] : []),
    { key: 'fee', Icon: CoinsIcon, label: t('detail.fees'), value: fee(doc.fees.summary) },
    ...(docCount ? [{ key: 'docs', Icon: FileTextIcon, label: t('detail.documents'), value: t('detail.documentsToPrepare', { count: docCount }) }] : []),
  ]
  return (
    <aside aria-labelledby="apply-summary" className="lg:sticky lg:top-sticky lg:pt-6">
      <Panel title={l(doc.name)} id="apply-summary">
        <dl className="flex flex-col gap-3">
          {rows.map((r) => (
            <div key={r.key} className="flex items-start gap-3">
              <r.Icon aria-hidden="true" className="mt-0.5 size-5 shrink-0 text-primary-700" />
              <div className="flex flex-col-reverse">
                <dt className="text-sm text-aeblack-500">{r.label}</dt>
                <dd className="font-medium text-aeblack-800">{r.value}</dd>
              </div>
            </div>
          ))}
        </dl>
      </Panel>
    </aside>
  )
}

export default function Apply() {
  const { slug = '' } = useParams()
  const { t, l } = useLocale()
  const { data: service, error, loading, reload } = useAsync((signal) => catalog.service(slug, signal), slug)
  const [done, setDone] = useState<CreateApplicationResponse>()
  const doc = service?.document
  usePageTitle(doc ? t('apply.title', { name: l(doc.name) }) : undefined)

  if (done && doc) {
    return (
      <PageContainer as="main" id="main-content" className="pt-4 pb-16">
        <SubmitSuccess applicationId={done.id} referenceNumber={done.referenceNumber} serviceName={l(doc.name)} hasFee={doc.fees.summary.type !== 'none' && !!doc.fees.summary.amount} />
      </PageContainer>
    )
  }

  return (
    <PageContainer as="main" id="main-content" className="pt-4 pb-16">
      <AegovBreadcrumbs key={doc?.slug ?? '-'} separator="chevron">
        <AegovBreadcrumbsItem href={localePath('/')}>{t('nav.home')}</AegovBreadcrumbsItem>
        <AegovBreadcrumbsItem href={localePath('/services')}>{t('nav.services')}</AegovBreadcrumbsItem>
        {doc && <AegovBreadcrumbsItem href={localePath(`/services/${doc.slug}`)}>{l(doc.name)}</AegovBreadcrumbsItem>}
      </AegovBreadcrumbs>
      {loading && !service && <SkeletonDetail facts={0} />}
      <LoadProblem error={error} reload={reload} className="my-6" notFoundTitle={t('detail.serviceNotFound')} backHref={'/services'} backLabel={t('nav.allServices')} />
      {doc && service && (
        <div className="mt-6 grid grid-cols-1 gap-8 lg:grid-cols-main-aside lg:gap-12">
          <div className="min-w-0 max-w-3xl">
            <h1 className="mb-8 text-h4 leading-tight font-bold tracking-tight text-balance text-aeblack-800 sm:text-h3">{t('apply.title', { name: l(doc.name) })}</h1>
            {!service.isActive ? (
              // A way forward, not a dead end: back to the service page or the catalogue.
              <div className="flex flex-col items-start gap-5">
                <AegovCallout variant="warning" className="block w-full">
                  {t('detail.notAvailable')}
                </AegovCallout>
                <div className="flex flex-wrap items-center gap-x-6 gap-y-3">
                  <AegovLink href={localePath(`/services/${doc.slug}`)} appearance="outline" variant="neutral-max" size="lg">
                    {t('apply.backToService')}
                  </AegovLink>
                  <AegovLink href={localePath('/services')}>
                    {t('nav.allServices')}
                    <ArrowEndIcon className="size-4" />
                  </AegovLink>
                </div>
              </div>
            ) : doc.application.mode === 'external' ? (
              <Panel title={t('apply.externalTitle')} id="apply-external">
                <div className="flex flex-col gap-4">
                  <HandoffNote doc={doc} className="text-aeblack-600" />
                  <div>
                    <StartServiceLink doc={doc} size="lg" />
                  </div>
                </div>
              </Panel>
            ) : !doc.application.form ? (
              <AegovCallout variant="info" className="block">
                {t('apply.noForm')}
              </AegovCallout>
            ) : (
              <ApplyForm service={service} onDone={setDone} />
            )}
          </div>
          <ApplySummary service={service} />
        </div>
      )}
    </PageContainer>
  )
}
