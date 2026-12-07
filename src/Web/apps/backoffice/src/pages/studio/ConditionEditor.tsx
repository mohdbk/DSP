import { useLocale, type ConditionOperator, type ConditionStep, type ProcessCondition, type ProcessDefinition, type ProcessDesignerMetadata } from '@/shared'
import { RadioChoice, SelectInput, TextInput } from '@/components/fields'
import { ListEditor } from '@/components/ListEditor'
import { conditionsOf, FIELD_FACT, MAX_CONDITIONS, needsValue, STEP_RESULT_FACT, STEP_RESULT_PATHS, TASK_OUTCOME_FACT, withConditions } from './processModel'
import { operatorLabel, stepSummary } from './stepMeta'
import { useFieldSuggestions } from './useFieldSuggestions'

/** Facts whose values are a fixed set (shown as a choice instead of free text). */
const FACT_VALUES: Record<string, string[]> = {
  applicantType: ['person', 'organization'],
  hasSubjectItem: ['true', 'false'],
}

/**
 * The conditions of a condition step: facts about the application, form fields (by path) and outcomes of earlier task
 * steps, combined with all/any. Edits always save the list shape (`conditions` + `match`).
 */
export function ConditionEditor({
  process,
  step,
  metadata,
  readOnly,
  errorFor,
  onChange,
}: {
  process: ProcessDefinition
  step: ConditionStep
  metadata?: ProcessDesignerMetadata
  readOnly: boolean
  errorFor: (field: string) => string | undefined
  onChange: (step: ConditionStep) => void
}) {
  const { t, l } = useLocale()
  const conditions = conditionsOf(step)
  const legacy = !step.conditions?.length && !!step.condition
  const match = step.match ?? 'all'
  const save = (next: ProcessCondition[], nextMatch = match) => {
    if (!readOnly) onChange(withConditions(step, next.slice(0, MAX_CONDITIONS), nextMatch))
  }
  /** Server errors for row i: "conditions[i].x", or "condition.x" while the step still has the legacy single shape. */
  const rowError = (i: number, part: string) => errorFor(`conditions[${i}].${part}`) ?? (legacy && i === 0 ? errorFor(`condition.${part}`) : undefined)

  // Field suggestions: the analyst picks a service whose form uses this process (not saved with the process).
  const { fieldPaths, picker } = useFieldSuggestions('cond')

  const taskSteps = process.steps.filter((s) => s.type === 'task')
  const restSteps = process.steps.filter((s) => s.type === 'rest')
  const factOptions = (metadata?.facts ?? []).map((f) => ({ value: f.code, label: l(f.name) || f.code }))
  const operatorsFor = (fact: string): ConditionOperator[] => metadata?.facts.find((f) => f.code === fact)?.operators ?? []

  const valueInput = (c: ProcessCondition, i: number, update: (next: ProcessCondition) => void) => {
    if (!needsValue(c.operator)) return null
    const value = c.value ?? ''
    const choice = (options: string[], label: (v: string) => string) => (
      <SelectInput
        id={`cond-${i}-value`}
        label={t('studio.value')}
        isRequired
        value={value}
        onChange={(v) => update({ ...c, value: v })}
        options={[...(options.includes(value) ? [] : [{ value, label: value || t('studio.registryChooseValue') }]), ...options.map((v) => ({ value: v, label: label(v) }))]}
        error={rowError(i, 'value')}
        isDisabled={readOnly}
      />
    )
    if (c.fact === TASK_OUTCOME_FACT) {
      const target = taskSteps.find((s) => s.id === c.step)
      if (target?.type === 'task') return choice(target.outcomes.map((o) => o.code), (code) => `${l(target.outcomes.find((o) => o.code === code)?.label) || code} · ${code}`)
    }
    if (FACT_VALUES[c.fact]) {
      return choice(FACT_VALUES[c.fact], (v) => t(`studioEntity.factValue.${c.fact}.${v}`, { defaultValue: t(`studio.factValue.${c.fact}.${v}`, { defaultValue: v }) }))
    }
    return <TextInput id={`cond-${i}-value`} label={t('studio.value')} hint={c.fact === FIELD_FACT ? t('studioCond.valueHint') : undefined} isRequired value={value} onChange={(v) => update({ ...c, value: v })} error={rowError(i, 'value')} dir="ltr" isReadonly={readOnly} />
  }

  return (
    <div className="flex flex-col gap-4">
      {errorFor('conditions') && <p className="text-sm text-destructive">{errorFor('conditions')}</p>}
      {conditions.some((c) => c.fact === FIELD_FACT) && picker}
      <ListEditor<ProcessCondition>
        label={t('studioCond.legend')}
        items={conditions}
        onChange={(next) => save(next)}
        create={() => ({ fact: FIELD_FACT, operator: 'equal', field: '', value: '' })}
        render={(c, update, i) => (
          <div className="flex flex-col gap-3">
            <div className="grid gap-4 sm:grid-cols-2">
              <SelectInput
                id={`cond-${i}-fact`}
                label={t('studio.factLabel')}
                isRequired
                value={c.fact}
                onChange={(fact) => {
                  const operators = operatorsFor(fact)
                  update({ ...c, fact, operator: operators.includes(c.operator) ? c.operator : (operators[0] ?? 'equal') })
                }}
                options={factOptions.some((f) => f.value === c.fact) ? factOptions : [...factOptions, { value: c.fact, label: c.fact }]}
                error={rowError(i, 'fact')}
                isDisabled={readOnly}
              />
              {c.fact === FIELD_FACT && (
                <TextInput
                  id={`cond-${i}-field`}
                  label={t('studioCond.field')}
                  hint={t('studioCond.fieldHint')}
                  isRequired
                  value={c.field ?? ''}
                  onChange={(field) => update({ ...c, field: field.trim() })}
                  suggestions={fieldPaths}
                  error={rowError(i, 'field')}
                  dir="ltr"
                  isReadonly={readOnly}
                />
              )}
              {c.fact === TASK_OUTCOME_FACT && (
                <SelectInput
                  id={`cond-${i}-step`}
                  label={t('studioCond.step')}
                  isRequired
                  value={c.step ?? ''}
                  onChange={(s) => update({ ...c, step: s || null, value: '' })}
                  options={[{ value: '', label: t('studioAssign.chooseStep') }, ...taskSteps.map((s) => ({ value: s.id, label: `${stepSummary(s, t, l)} · ${s.id}` }))]}
                  error={rowError(i, 'step')}
                  isDisabled={readOnly}
                />
              )}
              {c.fact === STEP_RESULT_FACT && (
                <SelectInput
                  id={`cond-${i}-call`}
                  label={t('studioRest.callStep')}
                  isRequired
                  value={c.step ?? ''}
                  onChange={(s) => update({ ...c, step: s || null })}
                  options={[{ value: '', label: t('studioAssign.chooseStep') }, ...restSteps.map((s) => ({ value: s.id, label: `${stepSummary(s, t, l)} · ${s.id}` }))]}
                  error={rowError(i, 'step')}
                  isDisabled={readOnly}
                />
              )}
            </div>
            {c.fact === STEP_RESULT_FACT && (
              <TextInput
                id={`cond-${i}-answer`}
                label={t('studioRest.answerPath')}
                hint={t('studioRest.answerPathHint')}
                isRequired
                value={c.field ?? ''}
                onChange={(field) => update({ ...c, field: field.trim() })}
                suggestions={STEP_RESULT_PATHS}
                error={rowError(i, 'field')}
                dir="ltr"
                isReadonly={readOnly}
              />
            )}
            <div className="grid gap-4 sm:grid-cols-2">
              <SelectInput
                id={`cond-${i}-operator`}
                label={t('studio.operatorLabel')}
                isRequired
                value={c.operator}
                onChange={(operator) => update({ ...c, operator: operator as ConditionOperator })}
                options={(operatorsFor(c.fact).length ? operatorsFor(c.fact) : [c.operator]).map((op) => ({ value: op, label: operatorLabel(op, t) }))}
                error={rowError(i, 'operator')}
                isDisabled={readOnly}
              />
              {valueInput(c, i, update)}
            </div>
          </div>
        )}
      />
      {conditions.length >= MAX_CONDITIONS && <p className="text-xs text-muted-foreground">{t('studioCond.max', { count: MAX_CONDITIONS })}</p>}
      {conditions.length > 1 && (
        <RadioChoice
          id="cond-match"
          label={t('studioCond.match')}
          value={match}
          onChange={(m) => save(conditions, m)}
          options={[
            { value: 'all', label: t('studioCond.matchAll') },
            { value: 'any', label: t('studioCond.matchAny') },
          ]}
        />
      )}
      {errorFor('match') && <p className="text-sm text-destructive">{errorFor('match')}</p>}
    </div>
  )
}
