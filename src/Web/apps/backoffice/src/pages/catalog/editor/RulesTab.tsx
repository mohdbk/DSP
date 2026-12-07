import { failedRules, useLocale, type ConditionOperator, type RuleCondition, type ServiceDocument, type SubmissionRule } from '@/shared'
import { ArrowSquareOutIcon, InfoIcon } from '@phosphor-icons/react'
import { useMemo, useState } from 'react'
import { FormSection } from '@/components/app/Page'
import { LField, RadioChoice, SelectInput, TextAreaInput, TextInput } from '@/components/fields'
import { ListEditor } from '@/components/ListEditor'
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { useEmptyL } from '@/components/useEmptyL'
import { schemaFieldPaths } from '../../studio/processModel'
import { operatorLabel } from '../../studio/stepMeta'
import type { FieldErrors } from './ServiceEditor'

const OPERATORS: ConditionOperator[] = ['equal', 'notEqual', 'greaterThan', 'greaterThanOrEqual', 'lessThan', 'lessThanOrEqual', 'contains', 'isSet', 'isNotSet']
const MAX_RULES = 20
const MAX_CONDITIONS = 10
const needsValue = (op: ConditionOperator) => op !== 'isSet' && op !== 'isNotSet'

/**
 * The service's terms: conditions on the application form that must hold before the citizen can submit (checked in the
 * portal before review and again by the server at submission and resubmission). Each rule has the message the
 * citizen sees, beside the fields it tests, when it is not met.
 */
export function RulesTab({ doc, onChange, errors }: { doc: ServiceDocument; onChange: (d: ServiceDocument) => void; errors: FieldErrors }) {
  const { t, l } = useLocale()
  const emptyL = useEmptyL()
  const rules = doc.application.rules ?? []
  const fields = useMemo(() => (doc.application.form ? schemaFieldPaths(doc.application.form.schema) : []), [doc.application.form])
  const save = (next: SubmissionRule[]) => onChange({ ...doc, application: { ...doc.application, rules: next.slice(0, MAX_RULES) } })
  /** Server errors use the document path ("application/rules/0/message"; a missing translation adds "/ar"). */
  const errorFor = (path: string) => {
    const full = `application/rules/${path}`
    return errors[full] ?? Object.entries(errors).find(([k]) => k.startsWith(`${full}/`))?.[1]
  }

  if (doc.application.mode === 'external') {
    return (
      <Alert variant="info">
        <ArrowSquareOutIcon aria-hidden="true" />
        <AlertTitle>{t('editor.external')}</AlertTitle>
        <AlertDescription>{t('rules.externalNote')}</AlertDescription>
      </Alert>
    )
  }

  return (
    <FormSection title={t('rules.title')} description={t('rules.lead')}>
      <Alert variant="info">
        <InfoIcon aria-hidden="true" />
        <AlertDescription>{t('rules.how')}</AlertDescription>
      </Alert>
      {errors['application/rules'] && <p className="text-sm text-destructive">{errors['application/rules']}</p>}
      <ListEditor<SubmissionRule>
        label={t('rules.legend')}
        items={rules}
        onChange={save}
        create={() => ({ conditions: [{ field: '', operator: 'equal', value: '' }], match: 'all', message: emptyL() })}
        render={(rule, update, i) => (
          <div className="flex flex-col gap-4">
            <LField
              id={`rule-${i}-message`}
              label={t('rules.message')}
              hint={t('rules.messageHint')}
              isRequired
              value={rule.message}
              onChange={(message) => update({ ...rule, message })}
              error={errorFor(`${i}/message`)}
            />
            {errorFor(`${i}/conditions`) && !rule.conditions.length && <p className="text-sm text-destructive">{errorFor(`${i}/conditions`)}</p>}
            <ListEditor<RuleCondition>
              label={t('rules.conditions')}
              items={rule.conditions}
              onChange={(conditions) => update({ ...rule, conditions: conditions.slice(0, MAX_CONDITIONS) })}
              create={() => ({ field: '', operator: 'equal', value: '' })}
              render={(c, set, j) => (
                <div className="grid gap-4 sm:grid-cols-3">
                  <TextInput
                    id={`rule-${i}-${j}-field`}
                    label={t('rules.field')}
                    hint={t('rules.fieldHint')}
                    isRequired
                    dir="ltr"
                    value={c.field}
                    suggestions={fields}
                    onChange={(field) => set({ ...c, field: field.trim() })}
                    error={errorFor(`${i}/conditions/${j}/field`)}
                  />
                  <SelectInput
                    id={`rule-${i}-${j}-operator`}
                    label={t('studio.operatorLabel')}
                    isRequired
                    value={c.operator}
                    onChange={(operator) => set({ ...c, operator: operator as ConditionOperator, value: needsValue(operator as ConditionOperator) ? c.value : null })}
                    options={OPERATORS.map((op) => ({ value: op, label: operatorLabel(op, t) }))}
                    error={errorFor(`${i}/conditions/${j}/operator`)}
                  />
                  {needsValue(c.operator) && (
                    <TextInput
                      id={`rule-${i}-${j}-value`}
                      label={t('studio.value')}
                      hint={t('studioCond.valueHint')}
                      isRequired
                      dir="ltr"
                      value={c.value ?? ''}
                      onChange={(value) => set({ ...c, value })}
                      error={errorFor(`${i}/conditions/${j}/value`)}
                    />
                  )}
                </div>
              )}
            />
            {rule.conditions.length > 1 && (
              <RadioChoice
                id={`rule-${i}-match`}
                label={t('studioCond.match')}
                value={rule.match ?? 'all'}
                onChange={(match) => update({ ...rule, match: match as 'all' | 'any' })}
                options={[
                  { value: 'all', label: t('studioCond.matchAll') },
                  { value: 'any', label: t('studioCond.matchAny') },
                ]}
              />
            )}
            <p className="text-xs text-muted-foreground">{t('rules.summary', { message: l(rule.message) || '…' })}</p>
          </div>
        )}
      />
      {rules.length > 0 && <RuleTry rules={rules} />}
    </FormSection>
  )
}

/** Try the rules against sample answers (JSON), to check them before publishing. */
function RuleTry({ rules }: { rules: SubmissionRule[] }) {
  const { t, l } = useLocale()
  const [sample, setSample] = useState('{}')
  let parsed: unknown
  let parseError: string | undefined
  try {
    parsed = JSON.parse(sample)
  } catch (e) {
    parseError = (e as Error).message
  }
  const failed = parsed === undefined ? [] : failedRules(rules, parsed)
  return (
    <div className="mt-2 flex flex-col gap-2 rounded-lg border border-dashed p-4">
      <TextAreaInput id="rules-try" label={t('rules.tryLabel')} hint={t('rules.tryHint')} mono rows={5} dir="ltr" value={sample} onChange={setSample} error={parseError ? t('editor.invalidJson', { message: parseError }) : undefined} />
      {!parseError && (
        <p className={failed.length ? 'text-sm text-destructive' : 'text-sm text-success'} role="status">
          {failed.length ? t('rules.tryFailed', { messages: failed.map((i) => l(rules[i].message) || `#${i + 1}`).join(' · ') }) : t('rules.tryPassed')}
        </p>
      )}
    </div>
  )
}
