import { AUDIENCES, fetchList, useLocale, type Audience, type ListQuery, type ServiceDocument, type Topic, type WorkflowOption } from '@/shared'
import { useCallback } from 'react'
import { ReferenceChecklist } from '@/components/app/ReferenceChecklist'
import { ServerCombobox } from '@/components/app/ServerCombobox'
import { FormSection } from '@/components/app/Page'
import { CheckboxInput, LField, RadioChoice, SelectInput, TextInput } from '@/components/fields'
import { useEmptyL } from '@/components/useEmptyL'
import { ListEditor } from '@/components/ListEditor'
import { fromCsv, fromCsvNumbers, toCsv } from './utils'

const UNITS = ['instant', 'minutes', 'hours', 'workingDays', 'days']

export function GeneralTab({ doc, onChange, topics, codeLocked, showErrors, errors = {} }: { doc: ServiceDocument; onChange: (d: ServiceDocument) => void; topics: Topic[]; codeLocked: boolean; showErrors?: boolean; errors?: Record<string, string> }) {
  const { t, l, languages } = useLocale()
  const emptyL = useEmptyL()
  const set = (patch: Partial<ServiceDocument>) => onChange({ ...doc, ...patch })
  const toggle = <T extends string>(list: T[] | undefined, value: T, on: boolean) => (on ? [...new Set([...(list ?? []), value])] : (list ?? []).filter((x) => x !== value))

  return (
    <div className="flex flex-col gap-6">
      <FormSection title={t('editor.basics')}>
        <div className="grid gap-4 md:grid-cols-3">
          <TextInput id="svc-code" label={t('catalog.code')} value={doc.code} onChange={(code) => set({ code: code.toUpperCase() })} isRequired isReadonly={codeLocked} dir="ltr" />
          <TextInput id="svc-slug" label={t('editor2.webAddress')} hint={t('editor2.webAddressHint', { slug: doc.slug || '…' })} error={errors.slug} value={doc.slug} onChange={(slug) => set({ slug: slug.toLowerCase().replace(/[^a-z0-9-]/g, '-') })} isRequired dir="ltr" />
          <SelectInput id="svc-topic" label={t('catalog.topic')} isRequired value={doc.topic} onChange={(topic) => set({ topic })} options={topics.map((tp) => ({ value: tp.slug, label: l(tp.name) }))} />
        </div>
        <LField id="svc-name" showErrors={showErrors} label={t('catalog.name')} value={doc.name} onChange={(name) => set({ name })} isRequired />
        <LField id="svc-summary" showErrors={showErrors} label={t('editor.summary')} value={doc.summary} onChange={(summary) => set({ summary })} multiline isRequired />
        <LField id="svc-description" showErrors={showErrors} label={t('editor.description')} value={doc.description} onChange={(description) => set({ description })} multiline isRequired />
      </FormSection>

      <FormSection>
        <fieldset className="flex flex-col gap-2">
          <legend className="mb-2 text-sm font-medium">{t('editor.audiences')}</legend>
          <div className="flex flex-wrap gap-6">
            {AUDIENCES.map((a) => (
              <CheckboxInput key={a} id={`aud-${a}`} label={t(`audience.${a}`)} checked={doc.audiences.includes(a)} onChange={(on) => set({ audiences: toggle<Audience>(doc.audiences, a, on) })} />
            ))}
          </div>
        </fieldset>
        <RadioChoice
          id="svc-type"
          label={t('editor.serviceType')}
          value={doc.serviceType ?? 'procedural'}
          onChange={(serviceType) => set({ serviceType })}
          options={(['procedural', 'informational', 'inquiry'] as const).map((v) => ({ value: v, label: t(`editor.serviceTypes.${v}`, { defaultValue: v }) }))}
        />
        <ReferenceChecklist
          id="svc-applicants"
          list="applicant-types"
          legend={t('editor.eligible')}
          hint={t('editor.eligibleHint')}
          value={doc.applicantTypes}
          onChange={(applicantTypes) => set({ applicantTypes })}
          error={errors.applicantTypes}
        />
        <LField id="svc-eligible" label={t('editor.eligibleNote')} hint={t('editor.eligibleNoteHint')} value={doc.eligibleApplicants} onChange={(eligibleApplicants) => set({ eligibleApplicants })} />
        <div className="grid gap-4 md:grid-cols-2">
          <TextInput
            id="svc-pt-value"
            label={t('editor.processingValue')}
            type="number"
            error={errors['processingTime.value'] ?? errors.processingTime}
            value={doc.processingTime?.value?.toString() ?? ''}
            onChange={(v) => set({ processingTime: { unit: doc.processingTime?.unit ?? 'workingDays', ...doc.processingTime, value: v ? Number(v) || undefined : undefined } })}
          />
          <SelectInput id="svc-pt-unit" label={t('editor.processingUnit')} value={doc.processingTime?.unit ?? ''} onChange={(unit) => set({ processingTime: { ...doc.processingTime, unit: unit || 'workingDays' } })} options={UNITS.map((u) => ({ value: u, label: t(`editor.units.${u}`, { defaultValue: u }) }))} />
        </div>
        <LField id="svc-pt-note" label={t('editor.processingNote')} hint={t('editor2.processingNoteHint')} error={errors['processingTime.note']} value={doc.processingTime?.note} onChange={(note) => set({ processingTime: { unit: 'workingDays', ...doc.processingTime, note } })} />
        <ReferenceChecklist id="svc-channels" list="application-channels" legend={t('editor.channels')} value={doc.channels} onChange={(channels) => set({ channels })} error={errors.channels} columns={2} />
        <LField id="svc-availability" label={t('editor.availability')} value={doc.availability} onChange={(availability) => set({ availability })} />
      </FormSection>

      <FormSection>
        <ListEditor label={t('editor.requirements')} items={doc.requirements} onChange={(requirements) => set({ requirements })} create={emptyL} render={(item, update, i) => <LField id={`req-${i}`} label={`${t('editor.text')} ${i + 1}`} value={item} onChange={update} isRequired />} />
        <ListEditor label={t('editor.outputs')} items={doc.outputs} onChange={(outputs) => set({ outputs })} create={emptyL} render={(item, update, i) => <LField id={`out-${i}`} label={`${t('editor.text')} ${i + 1}`} value={item} onChange={update} isRequired />} />
        <ListEditor label={t('editor.legalBasis')} items={doc.legalBasis} onChange={(legalBasis) => set({ legalBasis })} create={emptyL} render={(item, update, i) => <LField id={`law-${i}`} label={`${t('editor.text')} ${i + 1}`} value={item} onChange={update} isRequired />} />
        <LField id="svc-terms" label={t('editor.terms')} value={doc.termsAndConditions} onChange={(termsAndConditions) => set({ termsAndConditions })} multiline />
      </FormSection>

      <FormSection>
        <div className="grid gap-4 md:grid-cols-2">
          <TextInput id="svc-related" label={t('editor.related')} value={toCsv(doc.relatedServices)} onChange={(v) => set({ relatedServices: fromCsv(v) })} dir="ltr" />
          <TextInput id="svc-sdgs" label={t('editor.sdgs')} value={toCsv(doc.sdgs)} onChange={(v) => set({ sdgs: fromCsvNumbers(v) })} dir="ltr" />
          <TextInput id="svc-phone" label={t('editor.phone')} type="tel" value={doc.contact?.phone ?? ''} onChange={(phone) => set({ contact: { ...doc.contact, phone } })} dir="ltr" />
          <TextInput id="svc-email" label={t('editor.email')} type="email" value={doc.contact?.email ?? ''} onChange={(email) => set({ contact: { ...doc.contact, email } })} dir="ltr" />
          <TextInput id="svc-icon" label={t('catalog.icon')} value={doc.icon ?? ''} onChange={(icon) => set({ icon: icon || undefined })} dir="ltr" />
        </div>
        <fieldset className="flex flex-col gap-2">
          <legend className="mb-2 text-sm font-medium">{t('editor.keywords')}</legend>
          <div className="grid gap-3 md:grid-cols-2">
            {languages.map((lang) => (
              <TextInput
                key={lang.code}
                id={`kw-${lang.code}`}
                label={lang.nativeName}
                dir={lang.dir}
                lang={lang.code}
                value={toCsv(doc.searchKeywords?.[lang.code])}
                onChange={(v) => set({ searchKeywords: { ...doc.searchKeywords, [lang.code]: fromCsv(v) } })}
              />
            ))}
          </div>
        </fieldset>
        <CheckboxInput id="svc-popular" label={t('editor.mostRequested')} checked={!!doc.isMostRequested} onChange={(isMostRequested) => set({ isMostRequested })} />
      </FormSection>

      <FormSection title={t('editor.application')}>
        <RadioChoice
          id="svc-mode"
          label={t('editor.mode')}
          value={doc.application.mode}
          onChange={(mode) => set({ application: { ...doc.application, mode } })}
          options={[
            { value: 'internal' as const, label: t('editor.internal') },
            { value: 'external' as const, label: t('editor.external') },
          ]}
        />
        {doc.application.mode === 'external' ? (
          <>
            <TextInput id="svc-ext" label={t('editor.externalUrl')} type="url" isRequired value={doc.application.externalUrl ?? ''} error={errors['application.externalUrl']} onChange={(externalUrl) => set({ application: { ...doc.application, externalUrl } })} dir="ltr" />
            <LField
              id="svc-platform"
              label={t('editor2.platformName')}
              hint={t('editor2.platformNameHint')}
              value={doc.application.platformName}
              error={errors['application.platformName']}
              onChange={(platformName) => set({ application: { ...doc.application, platformName: Object.values(platformName).some((v) => v?.trim()) ? platformName : null } })}
            />
          </>
        ) : (
          <WorkflowPicker
            value={doc.application.workflow?.definitionId ?? ''}
            error={errors['application.workflow.definitionId'] ?? errors['application.workflow']}
            onChange={(definitionId) => set({ application: { ...doc.application, workflow: definitionId ? { definitionId } : undefined } })}
          />
        )}
        <CheckboxInput id="svc-login" label={t('editor.requiresLogin')} checked={doc.application.requiresLogin !== false} onChange={(requiresLogin) => set({ application: { ...doc.application, requiresLogin } })} />
      </FormSection>
    </div>
  )
}

/**
 * Platform default, platform workflows and published Service Studio processes, searched on the server. A deactivated
 * or unknown id stays as it is (an existing document is never silently changed) and is flagged; the server refuses to
 * publish it.
 */
function WorkflowPicker({ value, error, onChange }: { value: string; error?: string; onChange: (id: string) => void }) {
  const { t, l } = useLocale()
  const fetcher = useCallback((query: ListQuery, signal: AbortSignal) => fetchList<WorkflowOption>('/catalog/admin/workflows', query, signal), [])
  return (
    <ServerCombobox<WorkflowOption>
      id="svc-wf"
      label={t('editor.workflow')}
      hint={t('editor.workflowHint')}
      error={error}
      value={value || null}
      onChange={(v) => onChange(v ?? '')}
      fetcher={fetcher}
      valueField="id"
      valueOf={(w) => w.id}
      labelOf={(w) => `${l(w.name) || w.id}${w.kind === 'Process' ? ` (v${w.publishedVersion})` : ''}${w.isActive ? '' : ` — ${t('editor.workflowInactive')}`}`}
      detailOf={(w) => (w.description && l(w.description)) || w.id}
      sort={['-active', 'name']}
      placeholder={t('editor.workflowDefault')}
      allowClear
    />
  )
}
