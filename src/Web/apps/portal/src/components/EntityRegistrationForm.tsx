import { AegovButton } from '@aegov/designsystem-react'
import { ApiError, ProblemAlert, catalogApi, problemToErrorSchema, useAsync, useLocale, type DocumentGroup, type EntityType } from '@dsp/shared'
import { Panel, SchemaForm, UploadIcon } from '@dsp/ui'
import { useMemo, useState, type ReactNode } from 'react'
import { allDocuments, type PickedDocuments } from '../lib/documents'
import { mergeLookup } from '../lib/entityForms'
import { mapRegistrationError, maxAuthorizationDate, registrationForm, registrationProblems, type RegistrationFormData } from '../lib/entityRegistration'
import { DocumentUploads } from './DocumentUploads'
import { EntityLookup } from './EntityLookup'

/**
 * The entity registration form (new registrations and corrections): built from the entity type, with the registration
 * service's documents. The parent submits the application; errors come back in the data convention's paths.
 */
export function EntityRegistrationForm({
  type,
  documentGroups,
  termsText,
  initial,
  busy,
  error,
  documentsOptional,
  submitLabel,
  actions,
  readOnlyFields = [],
  onSubmit,
}: {
  type: EntityType
  documentGroups: DocumentGroup[]
  termsText?: string
  initial?: RegistrationFormData
  busy: boolean
  error: unknown
  documentsOptional?: boolean
  submitLabel: string
  actions?: ReactNode
  /** Form fields shown but not editable (a correction limited to other parts). */
  readOnlyFields?: string[]
  onSubmit: (data: RegistrationFormData, files: PickedDocuments) => void
}) {
  const { t, l, defaultLanguage } = useLocale()
  const [data, setData] = useState<RegistrationFormData>(initial ?? {})
  const [files, setFiles] = useState<PickedDocuments>({})
  const [localError, setLocalError] = useState<unknown>()
  const topics = useAsync((signal) => catalogApi.topics(signal), 'catalog:topics')
  const form = useMemo(() => registrationForm(type, t, l, termsText, topics.data ?? []), [type, t, l, termsText, topics.data])
  const documents = allDocuments(documentGroups)
  const role = type.roles.find((r) => r.code === data.roleCode)
  const latest = maxAuthorizationDate(role)
  const shown = mapRegistrationError(localError ?? error)

  const submit = (d: RegistrationFormData) => {
    const problems = registrationProblems(type, d, t)
    for (const doc of documents) if (!documentsOptional && doc.mandatory && !files[doc.code]) problems[`doc:${doc.code}`] = [t('apply.documentRequired', { document: l(doc.name) })]
    if (Object.keys(problems).length) {
      setLocalError(new ApiError(400, { title: t('entityRegX.checkFields'), errors: problems }))
      window.scrollTo({ top: 0, behavior: 'smooth' })
      return
    }
    setLocalError(undefined)
    onSubmit(d, files)
  }

  const docErrors = Object.fromEntries(
    Object.entries((localError instanceof ApiError && localError.problem.errors) || {})
      .filter(([k]) => k.startsWith('doc:'))
      .map(([k, v]) => [k.slice(4), v.join(' ')]),
  )

  return (
    <>
      <ProblemAlert error={shown} hideFieldErrors={shown instanceof ApiError && !!shown.problem.errors} />
      {!readOnlyFields.includes('identifiers') && <EntityLookup type={type} identifiers={data.identifiers} disabled={busy} onFound={(result) => setData((d) => mergeLookup(d, result))} />}
      <SchemaForm
        schema={form.schema}
        uiSchema={{
          ...form.uiSchema,
          validUntil: {
            ...(form.uiSchema.validUntil as object),
            'ui:description': latest ? t('entityRegX.validUntilWithin', { months: role!.maxAuthorizationMonths }) : t('entityRegX.validUntilHint'),
          },
          ...Object.fromEntries(readOnlyFields.map((key) => [key, { ...((form.uiSchema[key] as object | undefined) ?? {}), ...(key === 'validUntil' ? { 'ui:description': undefined } : {}), 'ui:readonly': true }])),
        }}
        fallbackLanguage={defaultLanguage}
        formData={data}
        onChange={(e) => setData((e.formData ?? {}) as RegistrationFormData)}
        extraErrors={problemToErrorSchema(shown) as never}
        disabled={busy}
        // Conditional profile fields (if/then/else): values of fields that no longer apply are dropped on submit.
        omitExtraData
        onSubmit={(d) => submit(d as RegistrationFormData)}
      >
        {documents.length > 0 && (
          <Panel title={t('entityRegX.documents')} id="registration-documents" icon={UploadIcon}>
            <DocumentUploads
              groups={documentGroups}
              value={files}
              allOptional={documentsOptional}
              isDisabled={busy}
              errors={docErrors}
              onChange={(code, file) => setFiles((prev) => ({ ...prev, [code]: file }))}
            />
          </Panel>
        )}
        <div className="flex flex-wrap justify-end gap-3">
          {actions}
          <AegovButton type="submit" size="lg" isLoading={busy}>
            {submitLabel}
          </AegovButton>
        </div>
      </SchemaForm>
    </>
  )
}
