import { AegovButton, AegovTimeline, AegovTimelineStep } from '@aegov/designsystem-react'
import { CheckIcon, ClockIcon, DownloadIcon, FileImageIcon, FilePdfIcon, FileTextIcon, SchemaForm, formatBytes, type RJSFSchema, type UiSchema } from '@dsp/ui'
import { useState } from 'react'
import { documentsApi } from '../api/endpoints'
import { FINAL_STATUSES, type ApplicationForm, type DocumentInfo, type HistoryEntry } from '../api/types'
import { useLocale } from '../i18n/useLocale'

/** Status history as an AEGOV vertical timeline (oldest first). */
export function StatusTimeline({ history, showChangedBy }: { history: HistoryEntry[]; showChangedBy?: boolean }) {
  const { t, l, formatDateTime } = useLocale()
  const sorted = [...history].sort((a, b) => a.at.localeCompare(b.at))
  return (
    <AegovTimeline key={`${sorted.length}-${sorted.at(-1)?.at ?? ''}`} orientation="vertical" variant="compact">
      {sorted.map((h, i) => {
        const last = i === sorted.length - 1
        const status = last && !FINAL_STATUSES.has(h.status) ? 'active' : 'completed'
        const reasons = (h.reasons ?? []).map((r) => l(r.label)).join('; ')
        const description = [formatDateTime(h.at), showChangedBy ? h.changedBy : undefined, reasons, h.note].filter(Boolean).join(' · ')
        return (
          <AegovTimelineStep key={`${h.status}-${h.at}-${i}`} status={status} description={description}>
            <span slot="icon">{status === 'active' ? <ClockIcon className="size-4" /> : <CheckIcon className="size-4" />}</span>
            {(h.statusName && l(h.statusName)) || t(`status.${h.status}`, { defaultValue: h.status })}
          </AegovTimelineStep>
        )
      })}
    </AegovTimeline>
  )
}

/** Uploaded documents with authenticated download (blob URL). */
export function DocumentsList({ documents, onError }: { documents: DocumentInfo[]; onError?: (err: unknown) => void }) {
  const { t, l, formatDateTime, locale } = useLocale()
  const [busy, setBusy] = useState<string>()
  if (documents.length === 0) return <p className="text-aeblack-600">{t('common.noValue')}</p>
  return (
    <ul className="divide-y divide-aeblack-100">
      {documents.map((d) => (
        <li key={d.id} className="flex flex-wrap items-center gap-3 py-3">
          {d.contentType?.includes('pdf') ? <FilePdfIcon className="size-7 shrink-0 text-aered-700" /> : d.contentType?.startsWith('image/') ? <FileImageIcon className="size-7 shrink-0 text-techblue-700" /> : <FileTextIcon className="size-7 shrink-0 text-primary-700" />}
          <div className="min-w-0 flex-1">
            <p className="font-medium text-aeblack-800">{l(d.documentTypeName) || d.documentType}</p>
            <p className="truncate text-sm text-aeblack-500">
              <span dir="auto">{d.fileName}</span> · {formatBytes(d.size, locale)} · {formatDateTime(d.uploadedAt)}
            </p>
          </div>
          <AegovButton
            appearance="soft"
            size="sm"
            isLoading={busy === d.id}
            onAegovButtonClick={async () => {
              setBusy(d.id)
              try {
                await documentsApi.download(d)
              } catch (err) {
                onError?.(err)
              } finally {
                setBusy(undefined)
              }
            }}
          >
            <DownloadIcon className="size-4" />
            {t('common.download')}
          </AegovButton>
        </li>
      ))}
    </ul>
  )
}

/** Application data rendered read-only with the schema snapshot it was submitted under. */
export function ApplicationDataView({ form, data }: { form: ApplicationForm; data: Record<string, unknown> }) {
  return (
    <SchemaForm schema={form.schema as RJSFSchema} uiSchema={form.uiSchema as UiSchema} formData={data} readonly showErrorList={false} noValidate liveValidate={undefined}>
      <></>
    </SchemaForm>
  )
}
