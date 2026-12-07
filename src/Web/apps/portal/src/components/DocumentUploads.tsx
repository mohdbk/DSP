import { AegovFileupload } from '@aegov/designsystem-react'
import { useLocale, type DocumentGroup } from '@dsp/shared'
import { DOCUMENT_TYPES, MAX_DOCUMENT_SIZE, type PickedDocuments } from '../lib/documents'

/** One AEGOV file upload per required document, grouped as in the service's `documentGroups`. */
export function DocumentUploads({
  groups,
  onChange,
  errors,
  allOptional,
  isDisabled,
}: {
  groups: DocumentGroup[]
  value: PickedDocuments
  onChange: (code: string, file: File | null) => void
  errors?: Record<string, string>
  allOptional?: boolean
  isDisabled?: boolean
}) {
  const { t, l } = useLocale()
  return (
    <div className="flex flex-col gap-8">
      {groups.map((g, gi) => (
        <div key={gi} className="flex flex-col gap-5">
          <div>
            <h3 className="text-lg font-bold text-aeblack-800">{l(g.title)}</h3>
            {g.condition && <p className="text-sm text-aeblack-600">{l(g.condition)}</p>}
          </div>
          {g.documents.map((d) => (
            <AegovFileupload
              key={d.code}
              fieldId={`doc-${d.code}`}
              name={d.code}
              label={allOptional || d.mandatory ? l(d.name) : `${l(d.name)} ${t('common.optional')}`}
              hint={(d.subItems ?? []).map((s) => l(s)).join(' · ')}
              labelHelp={t('apply.documentsHint')}
              accept={DOCUMENT_TYPES.join(',')}
              maxFileSize={MAX_DOCUMENT_SIZE}
              maxFiles={1}
              appearance="dropzone"
              isRequired={!allOptional && d.mandatory}
              isDisabled={isDisabled}
              isInvalid={!!errors?.[d.code]}
              errorMessage={errors?.[d.code] ?? ''}
              onAegovFileuploadChange={(e) => onChange(d.code, e.detail.files[0] ?? null)}
              onAegovFileuploadRemove={(e) => onChange(d.code, e.detail.remaining[0] ?? null)}
            />
          ))}
        </div>
      ))}
    </div>
  )
}
