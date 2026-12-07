import { fetchList, useLocale, type ListQuery, type RestConnector, type RestMethod, type RestStep } from '@/shared'
import { ServerCombobox } from '@/components/app/ServerCombobox'
import { useCallback, useState, type ReactNode } from 'react'
import { SelectInput, TextAreaInput, TextInput } from '@/components/fields'
import { cleanRestStep, parseStatuses, placeholdersOf } from './processModel'
import { useFieldSuggestions } from './useFieldSuggestions'

/** Facts a placeholder may use (server RestTemplate: facts with an input key, plus referenceNumber and applicationId). */
const PLACEHOLDER_FACTS = ['referenceNumber', 'applicationId', 'serviceCode', 'fee', 'currency', 'applicantType', 'hasSubjectItem']

/**
 * An external call: connector, method, path and body with {field:…}/{fact:…} placeholders, error statuses that still
 * count as an answer, and where to go on success and on failure.
 */
export function RestStepEditor({
  step,
  readOnly,
  errorFor,
  onChange,
  nextSelect,
}: {
  step: RestStep
  readOnly: boolean
  errorFor: (field: string) => string | undefined
  onChange: (step: RestStep) => void
  nextSelect: (id: string, label: string, value: string | null | undefined, set: (next: string | null) => void, field: string) => ReactNode
}) {
  const { t, l, formatNumber } = useLocale()
  const save = (next: RestStep) => {
    if (!readOnly) onChange(cleanRestStep(next))
  }
  const connectorsFetcher = useCallback((query: ListQuery, signal: AbortSignal) => fetchList<RestConnector>('/workflow/connectors', query, signal), [])
  const { fieldPaths, picker } = useFieldSuggestions('rest')
  const method = step.method ?? 'get'

  // Body and statuses are edited as text; they are saved once they parse. The inspector keys this editor by step id,
  // so the text starts fresh for each step.
  const [bodyText, setBodyText] = useState(() => (step.body ? JSON.stringify(step.body, null, 2) : ''))
  const [bodyError, setBodyError] = useState<string>()
  const [statusText, setStatusText] = useState(() => (step.acceptStatuses ?? []).join(', '))
  const [statusError, setStatusError] = useState<string>()

  const onBody = (text: string) => {
    setBodyText(text)
    if (text.trim() === '') {
      setBodyError(undefined)
      save({ ...step, body: null })
      return
    }
    try {
      const parsed: unknown = JSON.parse(text)
      if (!parsed || typeof parsed !== 'object' || Array.isArray(parsed)) throw new Error('object')
      setBodyError(undefined)
      save({ ...step, body: parsed as Record<string, unknown> })
    } catch {
      setBodyError(t('studioRest.bodyInvalid'))
    }
  }

  const onStatuses = (text: string) => {
    setStatusText(text)
    const statuses = parseStatuses(text)
    if (statuses === null) {
      setStatusError(t('studioRest.statusesInvalid'))
      return
    }
    setStatusError(undefined)
    save({ ...step, acceptStatuses: statuses })
  }

  const usedFields = [...placeholdersOf(step.path), ...placeholdersOf(bodyText)].filter((p) => p.kind === 'field')

  return (
    <>
      <ServerCombobox<RestConnector>
        id="rest-connector"
        label={t('studioRest.connector')}
        hint={t('studioRest.connectorHint')}
        isRequired
        isDisabled={readOnly}
        value={step.connector || null}
        onChange={(connector) => save({ ...step, connector: connector ?? '' })}
        fetcher={connectorsFetcher}
        valueOf={(c) => c.code}
        labelOf={(c) => `${l(c.name) || c.code}${c.isActive ? '' : ` (${t('studioRest.inactive')})`}`}
        detailOf={(c) => c.code}
        filters={{ isActive: ['true'] }}
        placeholder={t('studioRest.chooseConnector')}
        error={errorFor('connector')}
      />
      <div className="grid gap-4 sm:grid-cols-[auto_1fr]">
        <SelectInput
          id="rest-method"
          label={t('studioRest.method')}
          isRequired
          value={method}
          onChange={(m) => save({ ...step, method: m as RestMethod })}
          options={(['get', 'post', 'put'] as const).map((m) => ({ value: m, label: m.toUpperCase() }))}
          error={errorFor('method')}
          isDisabled={readOnly}
        />
        <TextInput id="rest-path" label={t('studioRest.path')} hint={t('studioRest.pathHint')} isRequired value={step.path} onChange={(path) => save({ ...step, path: path.trim() })} error={errorFor('path')} dir="ltr" isReadonly={readOnly} />
      </div>
      <details className="rounded-lg border border-dashed p-3 text-sm">
        <summary className="cursor-pointer font-medium">{t('studioRest.placeholders')}</summary>
        <div className="mt-2 flex flex-col gap-2 text-muted-foreground">
          <p>{t('studioRest.placeholdersHint')}</p>
          <p dir="ltr" className="font-mono text-xs">
            {'{field:licence/number}'} · {PLACEHOLDER_FACTS.map((f) => `{fact:${f}}`).join(' · ')}
          </p>
          {picker}
          {fieldPaths.length > 0 && (
            <ul dir="ltr" className="flex flex-wrap gap-1.5 font-mono text-xs">
              {fieldPaths.map((p) => (
                <li key={p} className="rounded bg-muted px-1.5 py-0.5">{`{field:${p}}`}</li>
              ))}
            </ul>
          )}
          {usedFields.length > 0 && fieldPaths.length > 0 && usedFields.some((u) => !fieldPaths.includes(u.name)) && (
            <p className="text-warning">{t('studioRest.unknownFields', { fields: usedFields.filter((u) => !fieldPaths.includes(u.name)).map((u) => u.name).join(', ') })}</p>
          )}
        </div>
      </details>
      {method !== 'get' && (
        <TextAreaInput id="rest-body" label={t('studioRest.body')} hint={t('studioRest.bodyHint')} value={bodyText} onChange={onBody} error={bodyError ?? errorFor('body')} dir="ltr" mono rows={6} isReadonly={readOnly} />
      )}
      <div className="grid gap-4 sm:grid-cols-2">
        <TextInput id="rest-accept" label={t('studioRest.acceptStatuses')} hint={t('studioRest.acceptStatusesHint')} value={statusText} onChange={onStatuses} error={statusError ?? errorFor('acceptStatuses')} dir="ltr" isReadonly={readOnly} />
        <SelectInput
          id="rest-retries"
          label={t('studioRest.retries')}
          hint={method === 'get' ? t('studioRest.retriesHint') : t('studioRest.retriesHintWrite')}
          value={String(step.retries ?? 0)}
          onChange={(v) => save({ ...step, retries: Number(v) || undefined })}
          options={[0, 1, 2, 3, 4, 5].map((n) => ({ value: String(n), label: n === 0 ? t('studioRest.noRetries') : t('studioRest.retryCount', { count: n, n: formatNumber(n) }) }))}
          error={errorFor('retries')}
          isDisabled={readOnly}
        />
      </div>
      <p className="text-xs text-muted-foreground">{t('studioRest.answerHint')}</p>
      <div className="grid gap-4 sm:grid-cols-2">
        {nextSelect('rest-next', t('studioRest.onSuccess'), step.next, (next) => save({ ...step, next }), 'next')}
        {nextSelect('rest-on-error', t('studioRest.onFailure'), step.onError, (onError) => save({ ...step, onError }), 'onError')}
      </div>
    </>
  )
}
