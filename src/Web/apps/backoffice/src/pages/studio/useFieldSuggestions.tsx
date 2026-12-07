import { catalogAdminApi, fetchList, useAsync, useLocale, type AdminServiceSummary, type ListQuery } from '@/shared'
import { useCallback, useMemo, useState } from 'react'
import { ServerCombobox } from '@/components/app/ServerCombobox'
import { schemaFieldPaths } from './processModel'

/**
 * Form field paths to suggest (e.g. "renewal/years"), read from a service the analyst picks (searched on the server):
 * a process does not know which services use it. The choice is not saved with the process.
 */
export function useFieldSuggestions(idPrefix: string) {
  const { t, l } = useLocale()
  const [serviceId, setServiceId] = useState('')
  const servicesFetcher = useCallback((query: ListQuery, signal: AbortSignal) => fetchList<AdminServiceSummary>('/catalog/admin/services', query, signal), [])
  const service = useAsync((signal) => (serviceId ? catalogAdminApi.get(serviceId, signal) : Promise.resolve(undefined)), `studio-condition-service:${serviceId}`)
  const fieldPaths = useMemo(() => {
    const doc = service.data?.draft?.document ?? service.data?.published?.document
    return doc?.application.form ? schemaFieldPaths(doc.application.form.schema) : []
  }, [service.data])

  const picker = (
    <ServerCombobox<AdminServiceSummary>
      id={`${idPrefix}-suggest-service`}
      label={t('studioCond.suggestFrom')}
      hint={t('studioCond.suggestFromHint')}
      value={serviceId || null}
      onChange={(v) => setServiceId(v ?? '')}
      fetcher={servicesFetcher}
      valueField="id"
      valueOf={(s) => s.id}
      labelOf={(s) => l(s.name) || s.code}
      detailOf={(s) => s.code}
      placeholder={t('studioCond.noService')}
      allowClear
    />
  )
  return { fieldPaths, picker }
}
