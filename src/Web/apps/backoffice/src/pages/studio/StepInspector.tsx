import { referenceApi, representativeActions, useAsync, useLocale, type ProcessDefinition, type ProcessDesignerMetadata, type ProcessDuration, type ProcessIssue, type ProcessStep, type AssignmentRule, type TaskStepOutcome } from '@/shared'
import { PlayIcon, TrashIcon, WarningCircleIcon, WarningIcon } from '@phosphor-icons/react'
import { useState } from 'react'
import { ToneBadge } from '@/components/app/StatusBadges'
import { CheckboxInput, LField, SelectInput, TextInput } from '@/components/fields'
import { ServerCombobox } from '@/components/app/ServerCombobox'
import { registryAdminApi, type RegistryItemType } from '../registry/api'
import { ListEditor } from '@/components/ListEditor'
import { useEmptyL } from '@/components/useEmptyL'
import { Button } from '@/components/ui/button'
import { ConditionEditor } from './ConditionEditor'
import { CertificateStepEditor } from './CertificateStepEditor'
import { RestStepEditor } from './RestStepEditor'
import { DurationField } from './DurationField'
import { KEBAB, withAssignment } from './processModel'
import { STEP_META, stepSummary } from './stepMeta'

export interface Choice {
  value: string
  label: string
}

/** Issues for one step; `field` matches the server's field names (e.g. "queue", "outcomes[Approve].label"). */
export function IssueList({ issues, onSelect }: { issues: ProcessIssue[]; onSelect?: (stepId: string) => void }) {
  const { t } = useLocale()
  if (issues.length === 0) return null
  return (
    <ul className="flex flex-col gap-1.5" aria-label={t('studio.issues')}>
      {issues.map((issue, i) => {
        const IssueIcon = issue.severity === 'Error' ? WarningCircleIcon : WarningIcon
        const body = (
          <>
            <IssueIcon weight="bold" className={issue.severity === 'Error' ? 'mt-0.5 size-4 shrink-0 text-destructive' : 'mt-0.5 size-4 shrink-0 text-warning'} aria-hidden="true" />
            <span>
              <span className="sr-only">{issue.severity === 'Error' ? t('studio.error') : t('studio.warning')}: </span>
              {issue.message}
              {issue.stepId && onSelect && (
                <span className="ms-1 font-mono text-xs text-muted-foreground" dir="ltr">
                  ({issue.stepId})
                </span>
              )}
            </span>
          </>
        )
        return (
          <li key={`${issue.code}-${issue.stepId}-${issue.field}-${i}`} className="text-sm">
            {issue.stepId && onSelect ? (
              <Button variant="ghost" className="h-auto w-full items-start justify-start gap-2 px-2 py-1.5 text-start font-normal whitespace-normal" onClick={() => onSelect(issue.stepId!)}>
                {body}
              </Button>
            ) : (
              <div className="flex items-start gap-2 px-2 py-1.5">{body}</div>
            )}
          </li>
        )
      })}
    </ul>
  )
}

export function StepInspector({
  process,
  step,
  metadata,
  issues,
  queues,
  notificationTypes,
  showErrors,
  readOnly,
  onChange,
  onRename,
  onDelete,
  onSetStart,
  onOpenStep,
}: {
  process: ProcessDefinition
  step: ProcessStep
  metadata?: ProcessDesignerMetadata
  issues: ProcessIssue[]
  queues?: Choice[]
  notificationTypes?: Choice[]
  /** Registry item types for "issue" steps (undefined when they could not be loaded: free text then). */
  /** @deprecated record types are picked with a server-searched combobox; kept for callers. */
  itemTypes?: Choice[]
  showErrors: boolean
  readOnly: boolean
  onChange: (step: ProcessStep) => void
  onRename: (to: string) => void
  onDelete: () => void
  onSetStart: () => void
  /** Opens another step in the drawer (e.g. a parallel step's join). */
  onOpenStep?: (id: string) => void
}) {
  const { t, l, formatNumber } = useLocale()
  const emptyL = useEmptyL()
  // Reference lists an outcome can take its reasons from (rejection reasons, correction reasons…).
  const referenceLists = useAsync((signal) => (step.type === 'task' ? referenceApi.lists(signal) : Promise.resolve([])), step.type === 'task' ? 'reference-lists' : '')
  const [idDraft, setIdDraft] = useState(step.id)
  const meta = STEP_META[step.type]
  const errorFor = (field: string) => issues.find((i) => i.field === field && i.severity === 'Error')?.message

  const idError = idDraft !== step.id && (!KEBAB.test(idDraft) ? t('studio.idFormat') : process.steps.some((s) => s.id === idDraft) ? t('studio.idTaken') : undefined)
  const commitId = () => {
    if (idDraft !== step.id && !idError) onRename(idDraft)
    else setIdDraft(step.id)
  }

  const targets: Choice[] = [
    { value: '', label: t('studio.endProcess') },
    ...process.steps.filter((s) => s.id !== step.id).map((s) => ({ value: s.id, label: `${stepSummary(s, t, l)} · ${s.id}` })),
  ]
  const nextSelect = (id: string, label: string, value: string | null | undefined, set: (next: string | null) => void, field: string) => (
    <SelectInput id={id} label={label} isFilter value={value ?? ''} onChange={(v) => set(v || null)} options={targets} error={errorFor(field)} isDisabled={readOnly} />
  )

  /** "Stop waiting after…" for payment, resubmission and task steps: a duration plus where the TimedOut exit leads. */
  const timeoutSection = (
    timeout: ProcessDuration | null | undefined,
    onTimeout: string | null | undefined,
    set: (timeout: ProcessDuration | null, onTimeout: string | null) => void,
    hint: string,
  ) => (
    <fieldset className="flex flex-col gap-3 rounded-lg border border-dashed p-3">
      <legend className="px-1 text-sm font-medium">{t('studio.timeoutLegend')}</legend>
      <DurationField
        id="step-timeout"
        label={t('studio.timeoutAfter')}
        hint={hint}
        optional
        value={timeout}
        onChange={(d) => set(d, d ? (onTimeout ?? null) : null)}
        error={errorFor('timeout')}
        readOnly={readOnly}
      />
      {timeout && nextSelect('step-on-timeout', t('studio.onTimeout'), onTimeout, (next) => set(timeout, next), 'onTimeout')}
    </fieldset>
  )

  const statusOptions = (metadata?.statuses ?? [step.type === 'status' ? step.status : '']).filter(Boolean).map((s) => ({ value: s, label: t(`status.${s}`, { defaultValue: s }) }))

  return (
    <div className="flex flex-col gap-5">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <ToneBadge tone={meta.tone} icon={meta.icon} label={t(`studio.type.${step.type}`)} />
        {!readOnly && (
          <div className="flex gap-1">
            {process.start !== step.id && (
              <Button variant="ghost" size="sm" onClick={onSetStart}>
                <PlayIcon className="rtl:-scale-x-100" aria-hidden="true" />
                {t('studio.makeStart')}
              </Button>
            )}
            <Button variant="ghost" size="sm" className="text-destructive hover:text-destructive" onClick={onDelete}>
              <TrashIcon aria-hidden="true" />
              {t('studio.deleteStep')}
            </Button>
          </div>
        )}
      </div>
      <p className="-mt-3 text-xs text-muted-foreground">{t(step.type === 'condition' ? 'studio.typeHelpCondition' : `studio.typeHelp.${step.type}`)}</p>

      <IssueList issues={issues} />

      <div className="grid gap-4 sm:grid-cols-2">
        <TextInput id="step-id" label={t('studio.stepId')} hint={t('studio.stepIdHint')} value={idDraft} onChange={setIdDraft} onBlur={commitId} error={idError || undefined} isRequired dir="ltr" isReadonly={readOnly} />
      </div>
      <LField id="step-label" label={t('studio.stepLabel')} hint={t('studio.stepLabelHint')} value={step.label} onChange={(label) => onChange({ ...step, label })} />

      {step.type === 'status' && (
        <>
          <SelectInput
            id="step-status"
            label={t('studio.status')}
            isRequired
            value={step.status}
            // The process's own status belongs to one stage: changing the stage drops it.
            onChange={(status) => onChange({ ...step, status, statusCode: (process.statuses ?? []).some((s) => s.code === step.statusCode && s.stage === status) ? step.statusCode : null })}
            options={statusOptions}
            error={errorFor('status')}
            isDisabled={readOnly}
          />
          {(process.statuses ?? []).some((s) => s.stage === step.status) || step.statusCode ? (
            <SelectInput
              id="step-status-name"
              label={t('studio.statusName')}
              hint={t('studio.statusNameHint')}
              value={step.statusCode ?? ''}
              onChange={(code) => onChange({ ...step, statusCode: code || null })}
              options={[
                { value: '', label: t('studio.statusNameStandard', { name: t(`status.${step.status}`, { defaultValue: step.status }) }) },
                ...(process.statuses ?? []).filter((s) => s.stage === step.status).map((s) => ({ value: s.code, label: `${l(s.internalName) || s.code} · ${l(s.externalName)}` })),
                ...(step.statusCode && !(process.statuses ?? []).some((s) => s.code === step.statusCode && s.stage === step.status) ? [{ value: step.statusCode, label: step.statusCode }] : []),
              ]}
              error={errorFor('statusCode')}
              isDisabled={readOnly}
            />
          ) : (
            <p className="-mt-2 text-xs text-muted-foreground">{t('studio.statusNameNone')}</p>
          )}
          <CheckboxInput id="step-note" label={t('studio.includeTaskNote')} description={t('studio.includeTaskNoteHint')} checked={!!step.includeTaskNote} onChange={(includeTaskNote) => onChange({ ...step, includeTaskNote })} isDisabled={readOnly} />
          {nextSelect('step-next', t('studio.next'), step.next, (next) => onChange({ ...step, next }), 'next')}
        </>
      )}

      {step.type === 'payment' && (
        <>
          <div className="grid gap-4 sm:grid-cols-2">
            <TextInput
              id="step-amount"
              label={t('studio.amount')}
              hint={t('studio.amountHint')}
              type="number"
              value={step.amount != null ? String(step.amount) : ''}
              onChange={(v) => onChange({ ...step, amount: v.trim() === '' ? null : Number(v) })}
              error={errorFor('amount')}
              dir="ltr"
              isReadonly={readOnly}
            />
            <TextInput
              id="step-currency"
              label={t('studio.currency')}
              hint={t('studio.currencyHint')}
              value={step.currency ?? ''}
              onChange={(v) => onChange({ ...step, currency: v.trim() === '' ? null : v.toUpperCase() })}
              error={errorFor('currency')}
              dir="ltr"
              isReadonly={readOnly}
            />
          </div>
          <TextInput
            id="step-quantity"
            label={t('studio.quantityField')}
            hint={t('studio.quantityFieldHint')}
            value={step.quantityField ?? ''}
            onChange={(v) => onChange({ ...step, quantityField: v.trim() === '' ? null : v.trim() })}
            error={errorFor('quantityField')}
            dir="ltr"
            isReadonly={readOnly}
          />
          {nextSelect('step-next', t('studio.next'), step.next, (next) => onChange({ ...step, next }), 'next')}
          {timeoutSection(step.timeout, step.onTimeout, (timeout, onTimeout) => onChange({ ...step, timeout, onTimeout }), t('studio.timeoutPaymentHint'))}
        </>
      )}

      {step.type === 'wait' && (
        <>
          <DurationField
            id="step-duration"
            label={t('studio.waitFor')}
            hint={t('studio.waitForHint')}
            value={step.duration}
            onChange={(d) => onChange({ ...step, duration: d ?? { amount: 1, unit: 'workingDays' } })}
            error={errorFor('duration')}
            readOnly={readOnly}
          />
          {nextSelect('step-next', t('studio.next'), step.next, (next) => onChange({ ...step, next }), 'next')}
        </>
      )}

      {step.type === 'task' && (
        <>
          <LField id="step-title" label={t('studio.taskTitle')} value={step.title} onChange={(title) => onChange({ ...step, title })} isRequired showErrors={showErrors} />
          <LField id="step-instructions" label={t('studio.instructions')} value={step.instructions} onChange={(instructions) => onChange({ ...step, instructions })} multiline />
          <div className="grid gap-4 sm:grid-cols-2">
            {queues && queues.length > 0 ? (
              <SelectInput
                id="step-queue"
                label={t('studio.queue')}
                hint={t('studio.queueHint')}
                isRequired
                value={step.queue}
                onChange={(queue) => onChange({ ...step, queue })}
                options={queues.some((q) => q.value === step.queue) ? queues : [...queues, { value: step.queue, label: step.queue }]}
                error={errorFor('queue')}
                isDisabled={readOnly}
              />
            ) : (
              <TextInput id="step-queue" label={t('studio.queue')} hint={t('studio.queueHint')} isRequired value={step.queue} onChange={(queue) => onChange({ ...step, queue: queue.toLowerCase() })} error={errorFor('queue')} dir="ltr" isReadonly={readOnly} />
            )}
          </div>
          <fieldset className="flex flex-col gap-3 rounded-lg border border-dashed p-3">
            <legend className="px-1 text-sm font-medium">{t('studioAssign.legend')}</legend>
            <SelectInput
              id="step-assignment-rule"
              label={t('studioAssign.rule')}
              hint={t(`studioAssign.ruleHint.${step.assignment?.rule ?? 'queue'}`)}
              isRequired
              value={step.assignment?.rule ?? 'queue'}
              onChange={(rule) => onChange(withAssignment(step, { rule: rule as AssignmentRule, step: step.assignment?.step ?? null }))}
              options={(['queue', 'sameOfficerAs', 'leaderOf'] as const).map((r) => ({ value: r, label: t(`studioAssign.ruleOption.${r}`) }))}
              error={errorFor('assignment.rule')}
              isDisabled={readOnly}
            />
            {step.assignment && step.assignment.rule !== 'queue' && (
              <SelectInput
                id="step-assignment-step"
                label={t('studioAssign.step')}
                hint={t('studioAssign.stepHint')}
                isRequired
                value={step.assignment.step ?? ''}
                onChange={(target) => onChange(withAssignment(step, { rule: step.assignment!.rule, step: target || null }))}
                options={[
                  { value: '', label: t('studioAssign.chooseStep') },
                  ...process.steps
                    .filter((s) => s.type === 'task')
                    .map((s) => ({ value: s.id, label: s.id === step.id ? t('studioAssign.thisStep') : `${stepSummary(s, t, l)} · ${s.id}` })),
                ]}
                error={errorFor('assignment.step')}
                isDisabled={readOnly}
              />
            )}
          </fieldset>
          <fieldset className="flex flex-col gap-3 rounded-lg border border-dashed p-3">
            <legend className="px-1 text-sm font-medium">{t('studio.slaLegend')}</legend>
            {/* Legacy dueInHours is shown as calendar hours and converted to an SLA on the first edit. */}
            <DurationField
              id="step-sla-due"
              label={t('studio.slaDue')}
              hint={t('studio.slaDueHint')}
              optional
              value={step.sla?.due ?? (step.dueInHours ? { amount: step.dueInHours, unit: 'hours' } : null)}
              onChange={(due) => onChange({ ...step, dueInHours: null, sla: due ? { warnBefore: null, escalateTo: null, ...step.sla, due } : null })}
              error={errorFor('sla.due') ?? errorFor('dueInHours')}
              readOnly={readOnly}
            />
            {(step.sla || step.dueInHours) && (
              <>
                <DurationField
                  id="step-sla-warn"
                  label={t('studio.slaWarnBefore')}
                  hint={t('studio.slaWarnBeforeHint')}
                  optional
                  defaultUnit="workingHours"
                  value={step.sla?.warnBefore}
                  onChange={(warnBefore) => {
                    const due = step.sla?.due ?? { amount: step.dueInHours ?? 72, unit: 'hours' as const }
                    onChange({ ...step, dueInHours: null, sla: { escalateTo: null, ...step.sla, due, warnBefore } })
                  }}
                  error={errorFor('sla.warnBefore')}
                  readOnly={readOnly}
                />
                <SelectInput
                  id="step-sla-escalate"
                  label={t('studio.slaEscalateTo')}
                  hint={t('studio.slaEscalateToHint')}
                  value={step.sla?.escalateTo ?? ''}
                  onChange={(escalateTo) => {
                    const due = step.sla?.due ?? { amount: step.dueInHours ?? 72, unit: 'hours' as const }
                    onChange({ ...step, dueInHours: null, sla: { warnBefore: null, ...step.sla, due, escalateTo: escalateTo || null } })
                  }}
                  options={[
                    { value: '', label: t('studio.slaNoEscalation') },
                    ...(queues ?? []).filter((q) => q.value !== step.queue),
                    ...(step.sla?.escalateTo && !(queues ?? []).some((q) => q.value === step.sla?.escalateTo) ? [{ value: step.sla.escalateTo, label: step.sla.escalateTo }] : []),
                  ]}
                  error={errorFor('sla.escalateTo')}
                  isDisabled={readOnly}
                />
              </>
            )}
          </fieldset>
          <ListEditor<TaskStepOutcome>
            label={t('studio.outcomes', { count: formatNumber(step.outcomes.length) })}
            items={step.outcomes}
            onChange={(outcomes) => onChange({ ...step, outcomes })}
            create={() => ({ code: `Outcome${step.outcomes.length + 1}`, label: emptyL(), style: 'secondary', next: null })}
            render={(o, update, index) => (
              <div className="flex flex-col gap-3">
                <div className="grid gap-3 sm:grid-cols-2">
                  <TextInput id={`outcome-${index}-code`} label={t('studio.outcomeCode')} hint={t('studio.outcomeCodeHint')} isRequired value={o.code} onChange={(code) => update({ ...o, code: code.replace(/[^A-Za-z0-9]/g, '') })} error={errorFor(`outcomes[${o.code}].code`)} dir="ltr" isReadonly={readOnly} />
                  <SelectInput
                    id={`outcome-${index}-style`}
                    label={t('studio.outcomeStyle')}
                    isRequired
                    value={o.style ?? 'secondary'}
                    onChange={(style) => update({ ...o, style: style as TaskStepOutcome['style'] })}
                    options={(metadata?.outcomeStyles ?? ['primary', 'secondary', 'danger']).map((s) => ({ value: s, label: t(`studio.style.${s}`) }))}
                    isDisabled={readOnly}
                  />
                </div>
                <LField id={`outcome-${index}-label`} label={t('studio.outcomeLabel')} value={o.label} onChange={(label) => update({ ...o, label })} isRequired showErrors={showErrors} />
                <CheckboxInput id={`outcome-${index}-note`} label={t('studio.requiresNote')} checked={!!o.requiresNote} onChange={(requiresNote) => update({ ...o, requiresNote })} isDisabled={readOnly} />
                <SelectInput
                  id={`outcome-${index}-reasons`}
                  label={t('studio.reasonList')}
                  hint={t('studio.reasonListHint')}
                  value={o.reasonList ?? ''}
                  onChange={(reasonList) => update({ ...o, reasonList: reasonList || null, reasonsRequired: reasonList ? o.reasonsRequired : false })}
                  options={[
                    { value: '', label: t('studio.noReasonList') },
                    ...(referenceLists.data ?? []).map((x) => ({ value: x.code, label: `${l(x.name)} · ${x.code}` })),
                    ...(o.reasonList && !(referenceLists.data ?? []).some((x) => x.code === o.reasonList) ? [{ value: o.reasonList, label: o.reasonList }] : []),
                  ]}
                  error={errorFor(`outcomes[${o.code}].reasonList`)}
                  isDisabled={readOnly}
                />
                {o.reasonList && (
                  <CheckboxInput id={`outcome-${index}-reasons-required`} label={t('studio.reasonsRequired')} checked={!!o.reasonsRequired} onChange={(reasonsRequired) => update({ ...o, reasonsRequired })} isDisabled={readOnly} />
                )}
                <CheckboxInput
                  id={`outcome-${index}-fields`}
                  label={t('studio.selectFields')}
                  description={t('studio.selectFieldsHint')}
                  checked={!!o.selectFields}
                  onChange={(selectFields) => update({ ...o, selectFields })}
                  isDisabled={readOnly}
                />
                {nextSelect(`outcome-${index}-next`, t('studio.then'), o.next, (next) => update({ ...o, next }), `outcomes[${o.code}].next`)}
              </div>
            )}
          />
          {timeoutSection(step.timeout, step.onTimeout, (timeout, onTimeout) => onChange({ ...step, timeout, onTimeout }), t('studio.timeoutTaskHint'))}
        </>
      )}

      {step.type === 'waitForResubmission' && (
        <>
          {nextSelect('step-next', t('studio.afterResubmission'), step.next, (next) => onChange({ ...step, next }), 'next')}
          {timeoutSection(step.timeout, step.onTimeout, (timeout, onTimeout) => onChange({ ...step, timeout, onTimeout }), t('studio.timeoutResubmissionHint'))}
        </>
      )}

      {step.type === 'notification' && (
        <>
          {notificationTypes && notificationTypes.length > 0 ? (
            <SelectInput
              id="step-ntype"
              label={t('studio.notificationType')}
              hint={t('studio.notificationTypeHint')}
              isRequired
              value={step.notificationType}
              onChange={(notificationType) => onChange({ ...step, notificationType })}
              options={notificationTypes.some((n) => n.value === step.notificationType) ? notificationTypes : [...notificationTypes, { value: step.notificationType, label: step.notificationType }]}
              error={errorFor('notificationType')}
              isDisabled={readOnly}
            />
          ) : (
            <TextInput id="step-ntype" label={t('studio.notificationType')} hint={t('studio.notificationTypeHint')} isRequired value={step.notificationType} onChange={(notificationType) => onChange({ ...step, notificationType })} error={errorFor('notificationType')} dir="ltr" isReadonly={readOnly} />
          )}
          <SelectInput
            id="step-naudience"
            label={t('studio.notificationAudience')}
            hint={t('studioEntity.notificationAudienceHint')}
            isRequired
            value={step.audience ?? 'applicant'}
            onChange={(audience) => onChange({ ...step, audience: audience as 'applicant' | 'representatives' })}
            options={(['applicant', 'representatives'] as const).map((a) => ({ value: a, label: t(`studioEntity.audienceOption.${a}`) }))}
            error={errorFor('audience')}
            isDisabled={readOnly}
          />
          <LField id="step-ntitle" label={t('studio.notificationTitle')} value={step.title} onChange={(title) => onChange({ ...step, title })} isRequired showErrors={showErrors} />
          <LField id="step-nbody" label={t('studio.notificationBody')} value={step.body} onChange={(body) => onChange({ ...step, body })} multiline isRequired showErrors={showErrors} />
          {nextSelect('step-next', t('studio.next'), step.next, (next) => onChange({ ...step, next }), 'next')}
        </>
      )}

      {step.type === 'parallel' && (
        <>
          <ListEditor<(typeof step.branches)[number]>
            label={t('studio.branches', { count: formatNumber(step.branches.length) })}
            items={step.branches}
            onChange={(branches) => onChange({ ...step, branches })}
            create={() => ({ id: `branch-${step.branches.length + 1}`, label: emptyL(), next: step.join })}
            render={(b, update, index) => (
              <div className="flex flex-col gap-3">
                <TextInput id={`branch-${index}-id`} label={t('studio.branchId')} isRequired value={b.id} onChange={(id) => update({ ...b, id: id.toLowerCase().replace(/[^a-z0-9-]/g, '-') })} error={errorFor(`branches[${b.id}].id`)} dir="ltr" isReadonly={readOnly} />
                <LField id={`branch-${index}-label`} label={t('studio.branchLabel')} value={b.label} onChange={(label) => update({ ...b, label })} />
                {nextSelect(`branch-${index}-next`, t('studio.branchFirstStep'), b.next, (next) => update({ ...b, next }), `branches[${b.id}].next`)}
              </div>
            )}
          />
          <div className="flex flex-wrap items-center justify-between gap-2 rounded-lg border p-3 text-sm">
            <span>
              {t('studio.closesAt')}{' '}
              <span className="font-mono" dir="ltr">
                {step.join}
              </span>
            </span>
            {onOpenStep && process.steps.some((s) => s.id === step.join) && (
              <Button variant="outline" size="sm" onClick={() => onOpenStep(step.join)}>
                {t('studio.openJoin')}
              </Button>
            )}
          </div>
        </>
      )}

      {step.type === 'join' && (
        <>
          <SelectInput
            id="join-mode"
            label={t('studio.joinMode')}
            hint={t(`studio.joinModeHint.${step.mode}`)}
            isRequired
            value={step.mode}
            onChange={(mode) => {
              const m = mode as typeof step.mode
              onChange(m === 'vote' ? { ...step, mode: m, approveOutcomes: step.approveOutcomes ?? ['Approve'], next: undefined } : { ...step, mode: m, approved: undefined, rejected: undefined })
            }}
            options={(['all', 'any', 'count', 'vote'] as const).map((m) => ({ value: m, label: t(`studio.joinModes.${m}`) }))}
            isDisabled={readOnly}
          />
          {step.mode === 'count' && (
            <TextInput id="join-count" label={t('studio.joinCount')} type="number" isRequired value={step.count != null ? String(step.count) : ''} onChange={(v) => onChange({ ...step, count: v.trim() === '' ? null : Math.round(Number(v)) })} error={errorFor('count')} dir="ltr" isReadonly={readOnly} />
          )}
          {step.mode === 'vote' && (
            <>
              <fieldset className="flex flex-col gap-2">
                <legend className="mb-1 text-sm font-medium">{t('studio.approveOutcomes')}</legend>
                <p className="-mt-1 text-xs text-muted-foreground">{t('studio.approveOutcomesHint')}</p>
                {[...new Set(process.steps.flatMap((s) => (s.type === 'task' ? s.outcomes.map((o) => o.code) : [])))].map((code) => (
                  <CheckboxInput
                    key={code}
                    id={`join-approve-${code}`}
                    label={code}
                    checked={(step.approveOutcomes ?? []).includes(code)}
                    onChange={(on) => onChange({ ...step, approveOutcomes: on ? [...new Set([...(step.approveOutcomes ?? []), code])] : (step.approveOutcomes ?? []).filter((c) => c !== code) })}
                    isDisabled={readOnly}
                  />
                ))}
                {errorFor('approveOutcomes') && <p className="text-sm text-destructive">{errorFor('approveOutcomes')}</p>}
              </fieldset>
              <TextInput id="join-required" label={t('studio.joinRequired')} hint={t('studio.joinRequiredHint')} type="number" value={step.required != null ? String(step.required) : ''} onChange={(v) => onChange({ ...step, required: v.trim() === '' ? null : Math.round(Number(v)) })} error={errorFor('required')} dir="ltr" isReadonly={readOnly} />
              <div className="grid gap-4 sm:grid-cols-2">
                {nextSelect('join-approved', t('studio.ifApproved'), step.approved, (approved) => onChange({ ...step, approved }), 'approved')}
                {nextSelect('join-rejected', t('studio.ifRejected'), step.rejected, (rejected) => onChange({ ...step, rejected }), 'rejected')}
              </div>
            </>
          )}
          {step.mode !== 'vote' && nextSelect('join-next', t('studio.next'), step.next, (next) => onChange({ ...step, next }), 'next')}
        </>
      )}

      {step.type === 'registry' && (
        <>
          <SelectInput
            id="reg-action"
            label={t('studio.registryActionLabel')}
            hint={t(`studioEntity.registryActionHint.${step.action}`)}
            isRequired
            value={step.action}
            onChange={(v) => {
              const action = v as typeof step.action
              onChange({
                ...step,
                action,
                itemType: action === 'issue' ? step.itemType : undefined,
                underSubjectItem: action === 'issue' ? step.underSubjectItem : undefined,
                months: action === 'issue' || action === 'renew' ? step.months : undefined,
                termField: action === 'issue' || action === 'renew' ? step.termField : undefined,
                termUnit: action === 'issue' || action === 'renew' ? step.termUnit : undefined,
                note: ['suspend', 'resume', 'revoke', 'cancel'].includes(action) ? step.note : undefined,
                previousOwnerRole: action === 'transferOwnership' ? step.previousOwnerRole : undefined,
              })
            }}
            options={[
              ...(['issue', 'renew', 'amend', 'suspend', 'resume', 'revoke', 'cancel', 'registerEntity'] as const).map((a) => ({ value: a, label: a === 'registerEntity' ? t('studioEntity.registryActionRegisterEntity') : t(`studio.registryAction.${a}`) })),
              ...representativeActions.map((a) => ({ value: a, label: t(`studioReps.action.${a}`) })),
            ]}
            error={errorFor('action')}
            isDisabled={readOnly}
          />
          {step.action === 'issue' && (
            <>
              <ServerCombobox<RegistryItemType>
                id="reg-type"
                label={t('studio.registryItemType')}
                hint={t('studio.registryItemTypeHint')}
                isRequired
                isDisabled={readOnly}
                value={step.itemType || null}
                onChange={(itemType) => onChange({ ...step, itemType })}
                fetcher={registryAdminApi.itemTypesPage}
                valueOf={(x) => x.code}
                labelOf={(x) => `${l(x.name) || x.code}${x.isActive ? '' : ` (${t('registry.inactive')})`}`}
                detailOf={(x) => x.code}
                placeholder={t('studio.registryChooseType')}
                error={errorFor('itemType')}
              />
              <CheckboxInput id="reg-under" label={t('studio.registryUnderSubject')} description={t('studio.registryUnderSubjectHint')} checked={!!step.underSubjectItem} onChange={(underSubjectItem) => onChange({ ...step, underSubjectItem })} isDisabled={readOnly} />
            </>
          )}
          {(step.action === 'issue' || step.action === 'renew') && (
            <>
              <TextInput id="reg-months" label={t('studio.registryTermMonths')} hint={t('studio.registryTermMonthsHint')} type="number" value={step.months != null ? String(step.months) : ''} onChange={(v) => onChange({ ...step, months: v.trim() === '' ? null : Math.round(Number(v)) })} error={errorFor('months')} dir="ltr" isReadonly={readOnly} />
              <div className="grid gap-3 sm:grid-cols-[1fr_auto]">
                <TextInput id="reg-term-field" label={t('studio.registryTermField')} hint={t('studio.registryTermFieldHint')} value={step.termField ?? ''} onChange={(v) => onChange({ ...step, termField: v.trim() === '' ? null : v.trim() })} error={errorFor('termField')} dir="ltr" isReadonly={readOnly} />
                <SelectInput
                  id="reg-term-unit"
                  label={t('studio.registryTermUnit')}
                  value={step.termUnit ?? 'years'}
                  onChange={(v) => onChange({ ...step, termUnit: v as 'years' | 'months' })}
                  options={[
                    { value: 'years', label: t('studio.registryTermUnitYears') },
                    { value: 'months', label: t('studio.registryTermUnitMonths') },
                  ]}
                  error={errorFor('termUnit')}
                  isDisabled={readOnly || !step.termField}
                />
              </div>
            </>
          )}
          {['suspend', 'resume', 'revoke', 'cancel'].includes(step.action) && (
            <TextInput id="reg-note" label={t('studio.registryNote')} hint={t('studio.registryNoteHint')} value={step.note ?? ''} onChange={(note) => onChange({ ...step, note: note || null })} error={errorFor('note')} isReadonly={readOnly} />
          )}
          {step.action === 'transferOwnership' && (
            <TextInput id="reg-previous-owner" label={t('studioReps.previousOwnerRole')} hint={t('studioReps.previousOwnerRoleHint')} value={step.previousOwnerRole ?? ''} onChange={(v) => onChange({ ...step, previousOwnerRole: v.trim() === '' ? null : v.trim().toLowerCase() })} error={errorFor('previousOwnerRole')} dir="ltr" isReadonly={readOnly} />
          )}
          {representativeActions.includes(step.action) ? (
            <div className="flex flex-col gap-1 text-xs text-muted-foreground">
              <p>{t('studioReps.entityNeeded')}</p>
              <p>{t(step.action === 'addRepresentative' ? 'studioReps.dataAdd' : 'studioReps.dataPerson')}</p>
            </div>
          ) : (
            step.action !== 'issue' && step.action !== 'registerEntity' && <p className="text-xs text-muted-foreground">{t('studio.registrySubjectNeeded')}</p>
          )}
          {nextSelect('reg-next', t('studio.next'), step.next, (next) => onChange({ ...step, next }), 'next')}
        </>
      )}

      {step.type === 'certificate' && <CertificateStepEditor key={step.id} step={step} readOnly={readOnly} errorFor={errorFor} onChange={onChange} nextSelect={nextSelect} />}

      {step.type === 'rest' && <RestStepEditor key={step.id} step={step} readOnly={readOnly} errorFor={errorFor} onChange={onChange} nextSelect={nextSelect} />}

      {step.type === 'condition' && (
        <>
          <ConditionEditor process={process} step={step} metadata={metadata} readOnly={readOnly} errorFor={errorFor} onChange={onChange} />
          <div className="grid gap-4 sm:grid-cols-2">
            {nextSelect('cond-then', t('studio.ifYes'), step.then, (then) => onChange({ ...step, then }), 'then')}
            {nextSelect('cond-else', t('studio.ifNo'), step.else, (otherwise) => onChange({ ...step, else: otherwise }), 'else')}
          </div>
        </>
      )}
    </div>
  )
}
