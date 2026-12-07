import { useLocale, type ProcessDefinition, type ProcessIssue, type ProcessStatusDefinition } from '@/shared'
import { LField, SelectInput, TextInput } from '@/components/fields'
import { ListEditor } from '@/components/ListEditor'
import { useEmptyL } from '@/components/useEmptyL'

/**
 * The process's own statuses (process settings): each is a name for a fixed stage, one for officers and one for the
 * applicant ("Awaiting site inspection" under Under review). Status steps pick one; lists, filters and SLAs keep using
 * the stage.
 */
export function ProcessStatusesEditor({ definition, stages, issues, showErrors, readOnly, onChange }: {
  definition: ProcessDefinition
  /** Stages a process can set (designer metadata). */
  stages: string[]
  issues: ProcessIssue[]
  showErrors: boolean
  readOnly: boolean
  onChange: (definition: ProcessDefinition) => void
}) {
  const { t, formatNumber } = useLocale()
  const emptyL = useEmptyL()
  const statuses = definition.statuses ?? []
  const errorFor = (field: string) => (showErrors ? issues.find((i) => i.field === field && i.severity === 'Error')?.message : undefined)
  const usedBy = (code: string) => definition.steps.filter((s) => s.type === 'status' && s.statusCode === code).length

  return (
    <div className="flex flex-col gap-2">
      <p className="text-sm text-muted-foreground">{t('studio.statusesHint')}</p>
      <ListEditor<ProcessStatusDefinition>
        label={t('studio.statuses', { count: formatNumber(statuses.length) })}
        items={statuses}
        onChange={(next) => {
          // Renaming a code (same list, same order) follows through to the steps using it; a removed status stops being
          // set by them (they fall back to the stage's standard name).
          const renamed = new Map<string, string>()
          if (next.length === statuses.length) next.forEach((s, i) => statuses[i].code !== s.code && renamed.set(statuses[i].code, s.code))
          const codes = new Set(next.map((s) => s.code))
          onChange({
            ...definition,
            statuses: next,
            steps: definition.steps.map((s) => {
              if (s.type !== 'status' || !s.statusCode) return s
              const code = renamed.get(s.statusCode) ?? s.statusCode
              return { ...s, statusCode: codes.has(code) ? code : null }
            }),
          })
        }}
        create={() => ({ code: `status-${statuses.length + 1}`, stage: 'UnderReview', internalName: emptyL(), externalName: emptyL() })}
        render={(s, update, index) => (
          <div className="flex flex-col gap-3">
            <div className="grid gap-3 sm:grid-cols-2">
              <TextInput
                id={`status-${index}-code`}
                label={t('studio.statusCode')}
                hint={usedBy(s.code) ? t('studio.statusUsedBy', { count: usedBy(s.code) }) : t('studio.statusCodeHint')}
                isRequired
                value={s.code}
                onChange={(code) => update({ ...s, code: code.toLowerCase().replace(/[^a-z0-9-]/g, '-') })}
                error={errorFor(`statuses[${index}].code`)}
                dir="ltr"
                isReadonly={readOnly}
              />
              <SelectInput
                id={`status-${index}-stage`}
                label={t('studio.statusStage')}
                isRequired
                value={s.stage}
                onChange={(stage) => update({ ...s, stage })}
                options={stages.map((x) => ({ value: x, label: t(`status.${x}`, { defaultValue: x }) }))}
                error={errorFor(`statuses[${index}].stage`)}
                isDisabled={readOnly}
              />
            </div>
            <LField id={`status-${index}-internal`} label={t('studio.statusInternalName')} hint={t('studio.statusInternalNameHint')} value={s.internalName} onChange={(internalName) => update({ ...s, internalName })} isRequired showErrors={showErrors} />
            <LField id={`status-${index}-external`} label={t('studio.statusExternalName')} hint={t('studio.statusExternalNameHint')} value={s.externalName} onChange={(externalName) => update({ ...s, externalName })} isRequired showErrors={showErrors} />
          </div>
        )}
      />
    </div>
  )
}
