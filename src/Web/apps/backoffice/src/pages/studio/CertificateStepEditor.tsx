import { fetchList, useLocale, type CertificateStep, type CertificateTemplate, type ListQuery } from '@/shared'
import { useCallback } from 'react'
import { ServerCombobox } from '@/components/app/ServerCombobox'
import type { ReactNode } from 'react'

/** A certificate step: which layout to issue (managed on the Certificate layouts page) and where to go next. */
export function CertificateStepEditor({
  step,
  readOnly,
  errorFor,
  onChange,
  nextSelect,
}: {
  step: CertificateStep
  readOnly: boolean
  errorFor: (field: string) => string | undefined
  onChange: (step: CertificateStep) => void
  nextSelect: (id: string, label: string, value: string | null | undefined, set: (next: string | null) => void, field: string) => ReactNode
}) {
  const { t, l } = useLocale()
  const templatesFetcher = useCallback((query: ListQuery, signal: AbortSignal) => fetchList<CertificateTemplate>('/documents/admin/certificate-templates', query, signal), [])
  const set = (template: string) => !readOnly && onChange({ ...step, template })

  return (
    <>
      <ServerCombobox<CertificateTemplate>
        id="cert-template"
        label={t('studioCert.template')}
        hint={t('studioCert.templateHint')}
        isRequired
        isDisabled={readOnly}
        value={step.template || null}
        onChange={(v) => set(v ?? '')}
        fetcher={templatesFetcher}
        valueOf={(x) => x.code}
        labelOf={(x) => `${l(x.name) || x.code}${x.isActive ? '' : ` (${t('studioCert.inactive')})`}`}
        detailOf={(x) => x.code}
        filters={{ isActive: ['true'] }}
        placeholder={t('studioCert.chooseTemplate')}
        error={errorFor('template')}
      />
      <p className="text-xs text-muted-foreground">{t('studioCert.recordHint')}</p>
      {nextSelect('cert-next', t('studio.next'), step.next, (next) => onChange({ ...step, next }), 'next')}
    </>
  )
}
