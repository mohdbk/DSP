import { useLocale, type ServiceDocument } from '@/shared'
import { FormSection } from '@/components/app/Page'
import { CheckboxInput, LField, RadioChoice, SelectInput, TextInput } from '@/components/fields'
import { useEmptyL } from '@/components/useEmptyL'
import { ListEditor } from '@/components/ListEditor'
import { fromCsvNumbers, toCsv } from './utils'

interface TabProps {
  doc: ServiceDocument
  onChange: (d: ServiceDocument) => void
  /** Server validation errors by document path (see ServiceEditor). */
  errors?: Record<string, string>
}

export function FeesTab({ doc, onChange, errors = {} }: TabProps) {
  const { t, currencies, currencyName, defaultCurrency } = useLocale()
  const emptyL = useEmptyL()
  const fees = doc.fees
  const setFees = (patch: Partial<ServiceDocument['fees']>) => onChange({ ...doc, fees: { ...fees, ...patch } })
  return (
    <div className="flex flex-col gap-6">
      <FormSection className="grid gap-4 md:grid-cols-3">
        <SelectInput
          id="fee-type"
          label={t('editor.feeType')}
          isRequired
          value={fees.summary.type}
          onChange={(v) => setFees({ summary: { ...fees.summary, type: (v || 'none') as 'none' | 'fixed' | 'from' } })}
          options={[
            { value: 'none', label: t('editor.feeNone') },
            { value: 'fixed', label: t('editor.feeFixed') },
            { value: 'from', label: t('editor.feeFrom') },
          ]}
        />
        <TextInput id="fee-amount" label={t('editor.amount')} type="number" isDisabled={fees.summary.type === 'none'} value={fees.summary.amount?.toString() ?? ''} onChange={(v) => setFees({ summary: { ...fees.summary, amount: v ? Number(v) || 0 : undefined } })} />
        <SelectInput
          id="fee-currency"
          label={t('editor.currency')}
          hint={t('editor.currencyHint')}
          isRequired={fees.summary.type !== 'none'}
          isDisabled={fees.summary.type === 'none'}
          value={fees.summary.currency || defaultCurrency}
          onChange={(currency) => setFees({ summary: { ...fees.summary, currency } })}
          error={errors['fees/summary/currency'] ?? errors['fees.summary.currency']}
          options={[
            ...currencies.map((c) => ({ value: c.code, label: `${c.code} · ${currencyName(c.code)}` })),
            // A stored code that is no longer enabled stays visible so the editor can change it.
            ...(fees.summary.currency && !currencies.some((c) => c.code === fees.summary.currency) ? [{ value: fees.summary.currency, label: `${fees.summary.currency} · ${t('editor.currencyDisabled')}` }] : []),
          ]}
        />
      </FormSection>
      <FormSection>
        <ListEditor
          label={t('editor.feeGroups')}
          items={fees.groups}
          onChange={(groups) => setFees({ groups })}
          create={() => ({ title: emptyL(), items: [] })}
          render={(g, update, gi) => (
            <div className="flex flex-col gap-4">
              <LField id={`fg-${gi}`} label={t('editor.groupTitle')} value={g.title} onChange={(title) => update({ ...g, title })} isRequired />
              <ListEditor
                label={t('editor.items')}
                items={g.items}
                onChange={(items) => update({ ...g, items })}
                create={() => ({ label: emptyL(), amount: 0 })}
                render={(it, upd, ii) => (
                  <div className="flex flex-col gap-3">
                    <LField id={`fg-${gi}-${ii}`} label={t('editor.label')} hint={t('editor2.feeLabelHint')} value={it.label} onChange={(label) => upd({ ...it, label })} isRequired error={errors[`fees.groups[${gi}].items[${ii}].label`]} />
                    <TextInput id={`fg-${gi}-${ii}-amt`} label={t('editor.amount')} type="number" isRequired value={String(it.amount)} onChange={(v) => upd({ ...it, amount: Number(v) || 0 })} />
                  </div>
                )}
              />
            </div>
          )}
        />
      </FormSection>
      <FormSection>
        <ListEditor
          label={t('editor.fines')}
          items={fees.fines}
          onChange={(fines) => setFees({ fines })}
          create={() => ({ text: emptyL(), amounts: [] })}
          render={(f, update, i) => (
            <div className="flex flex-col gap-3">
              <LField id={`fine-${i}`} label={t('editor.fineText')} value={f.text} onChange={(text) => update({ ...f, text })} isRequired />
              <TextInput id={`fine-${i}-amt`} label={t('editor.fineAmounts')} value={toCsv(f.amounts)} onChange={(v) => update({ ...f, amounts: fromCsvNumbers(v) })} dir="ltr" />
            </div>
          )}
        />
      </FormSection>
    </div>
  )
}

export function DocumentsTab({ doc, onChange, errors = {} }: TabProps) {
  const { t } = useLocale()
  const emptyL = useEmptyL()
  return (
    <FormSection>
      <ListEditor
        label={t('editor.documentGroups')}
        items={doc.documentGroups}
        onChange={(documentGroups) => onChange({ ...doc, documentGroups })}
        create={() => ({ title: emptyL(), condition: null, documents: [] })}
        render={(g, update, gi) => (
          <div className="flex flex-col gap-4">
            <LField id={`dg-${gi}`} label={t('editor.groupTitle')} value={g.title} onChange={(title) => update({ ...g, title })} isRequired />
            <LField id={`dg-${gi}-cond`} label={t('editor.condition')} value={g.condition} onChange={(condition) => update({ ...g, condition: Object.values(condition).some(Boolean) ? condition : null })} />
            <ListEditor
              label={t('editor.documents')}
              items={g.documents}
              onChange={(documents) => update({ ...g, documents })}
              create={() => ({ code: '', name: emptyL(), mandatory: true, subItems: [] })}
              render={(d, upd, di) => (
                <div className="flex flex-col gap-3">
                  <div className="flex flex-wrap items-center gap-4">
                    <TextInput className="min-w-48 flex-1" id={`dg-${gi}-${di}-code`} label={t('editor.docCode')} isRequired value={d.code} onChange={(code) => upd({ ...d, code: code.toUpperCase() })} dir="ltr" />
                    <CheckboxInput id={`dg-${gi}-${di}-mand`} label={t('editor.mandatory')} checked={d.mandatory} onChange={(mandatory) => upd({ ...d, mandatory })} />
                  </div>
                  <LField id={`dg-${gi}-${di}-name`} label={t('catalog.name')} hint={t('editor2.docNameHint')} value={d.name} onChange={(name) => upd({ ...d, name })} isRequired error={errors[`documentGroups[${gi}].documents[${di}].name`]} />
                  <LField id={`dg-${gi}-${di}-details`} label={t('editor2.docDetails')} hint={t('editor2.docDetailsHint')} multiline value={d.description} onChange={(description) => upd({ ...d, description: Object.values(description).some((v) => v?.trim()) ? description : undefined })} error={errors[`documentGroups[${gi}].documents[${di}].description`]} />
                  <ListEditor label={t('editor.subItems')} items={d.subItems} onChange={(subItems) => upd({ ...d, subItems })} create={emptyL} render={(s, u, si) => <LField id={`dg-${gi}-${di}-s${si}`} label={`${t('editor.text')} ${si + 1}`} value={s} onChange={u} isRequired />} />
                </div>
              )}
            />
          </div>
        )}
      />
    </FormSection>
  )
}

export function StepsTab({ doc, onChange }: TabProps) {
  const { t } = useLocale()
  const emptyL = useEmptyL()
  return (
    <FormSection>
      <ListEditor
        label={t('editor.steps')}
        items={doc.steps}
        onChange={(steps) => onChange({ ...doc, steps })}
        create={() => ({ actor: 'applicant' as const, text: emptyL() })}
        render={(s, update, i) => (
          <div className="flex flex-col gap-3">
            <RadioChoice
              id={`actor-${i}`}
              label={t('editor.actor')}
              value={s.actor}
              onChange={(actor) => update({ ...s, actor })}
              options={[
                { value: 'applicant' as const, label: t('editor.applicant') },
                { value: 'entity' as const, label: t('editor.entity') },
              ]}
            />
            <LField id={`step-${i}`} label={t('editor.text')} value={s.text} onChange={(text) => update({ ...s, text })} multiline isRequired />
          </div>
        )}
      />
    </FormSection>
  )
}

export function FaqsTab({ doc, onChange }: TabProps) {
  const { t } = useLocale()
  const emptyL = useEmptyL()
  return (
    <FormSection>
      <ListEditor
        label={t('editor.faqs')}
        items={doc.faqs}
        onChange={(faqs) => onChange({ ...doc, faqs })}
        create={() => ({ question: emptyL(), answer: emptyL() })}
        render={(f, update, i) => (
          <div className="flex flex-col gap-3">
            <LField id={`faq-${i}-q`} label={t('editor.question')} value={f.question} onChange={(question) => update({ ...f, question })} isRequired />
            <LField id={`faq-${i}-a`} label={t('editor.answer')} value={f.answer} onChange={(answer) => update({ ...f, answer })} multiline isRequired />
          </div>
        )}
      />
    </FormSection>
  )
}
